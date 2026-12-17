using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Campus_Bazaar_v1.Models;

namespace Campus_Bazaar_v1.Services
{
    public class JwtTokenService
    {
        private readonly IConfiguration _configuration;
        private readonly string _secret;

        public JwtTokenService(IConfiguration configuration, IWebHostEnvironment environment, ILogger<JwtTokenService> logger)
        {
            _configuration = configuration;
            var configuredKey = configuration["Jwt:Key"];
            if (string.IsNullOrWhiteSpace(configuredKey))
            {
                if (!environment.IsDevelopment())
                {
                    throw new InvalidOperationException("Jwt:Key must be configured outside Development. Set it using a secure environment variable such as Jwt__Key.");
                }

                configuredKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
                logger.LogWarning("Jwt:Key is not configured. Using a process-local development key; tokens will expire when the application restarts.");
            }

            if (Encoding.UTF8.GetByteCount(configuredKey) < 32)
            {
                throw new InvalidOperationException("Jwt:Key must contain at least 32 bytes.");
            }

            _secret = configuredKey;
        }

        public (string Token, DateTime ExpiresAtUtc) GenerateToken(User user)
        {
            var jwtSection = _configuration.GetSection("Jwt");
            var issuer = jwtSection["Issuer"] ?? "CampusBazaarApi";
            var audience = jwtSection["Audience"] ?? "CampusBazaarClient";
            var expiryMinutes = int.TryParse(jwtSection["ExpiryMinutes"], out var mins) && mins > 0 ? mins : 1440;

            var now = DateTime.UtcNow;
            var expiresAt = now.AddMinutes(expiryMinutes);
            var epochNow = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var epochExp = new DateTimeOffset(expiresAt).ToUnixTimeSeconds();

            var header = new Dictionary<string, string>
            {
                ["alg"] = "HS256",
                ["typ"] = "JWT"
            };

            var payload = new Dictionary<string, object>
            {
                ["sub"] = user.UserId.ToString(),
                ["nameid"] = user.UserId.ToString(),
                [ClaimTypes.NameIdentifier] = user.UserId.ToString(),
                ["email"] = user.Email,
                [ClaimTypes.Email] = user.Email,
                ["name"] = user.FullName,
                [ClaimTypes.Name] = user.FullName,
                ["role"] = user.Role,
                [ClaimTypes.Role] = user.Role,
                ["regNo"] = user.RegistrationNumber,
                ["status"] = user.AccountStatus,
                ["iss"] = issuer,
                ["aud"] = audience,
                ["iat"] = epochNow,
                ["exp"] = epochExp
            };

            var encodedHeader = Base64UrlEncode(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(header)));
            var encodedPayload = Base64UrlEncode(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload)));
            var signingInput = $"{encodedHeader}.{encodedPayload}";

            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(_secret));
            var signatureBytes = hmac.ComputeHash(Encoding.UTF8.GetBytes(signingInput));
            var encodedSignature = Base64UrlEncode(signatureBytes);

            return ($"{signingInput}.{encodedSignature}", expiresAt);
        }

        public ClaimsPrincipal? ValidateToken(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                return null;
            }

            var parts = token.Split('.');
            if (parts.Length != 3)
            {
                return null;
            }

            try
            {
                using var headerDocument = JsonDocument.Parse(Base64UrlDecode(parts[0]));
                if (headerDocument.RootElement.ValueKind != JsonValueKind.Object ||
                    !headerDocument.RootElement.TryGetProperty("alg", out var algorithm) ||
                    algorithm.ValueKind != JsonValueKind.String ||
                    algorithm.GetString() != "HS256")
                {
                    return null;
                }
            }
            catch (JsonException)
            {
                return null;
            }
            catch (FormatException)
            {
                return null;
            }

            var signingInput = $"{parts[0]}.{parts[1]}";
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(_secret));
            var expectedSignature = hmac.ComputeHash(Encoding.UTF8.GetBytes(signingInput));

            byte[] providedSignature;
            try
            {
                providedSignature = Base64UrlDecode(parts[2]);
            }
            catch
            {
                return null;
            }

            if (providedSignature.Length != expectedSignature.Length ||
                !CryptographicOperations.FixedTimeEquals(providedSignature, expectedSignature))
            {
                return null;
            }

            Dictionary<string, JsonElement>? payloadMap;
            try
            {
                var payloadBytes = Base64UrlDecode(parts[1]);
                payloadMap = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(payloadBytes);
            }
            catch
            {
                return null;
            }

            if (payloadMap == null ||
                !payloadMap.TryGetValue("exp", out var expElement) ||
                !payloadMap.TryGetValue("iss", out var issuerElement) ||
                issuerElement.ValueKind != JsonValueKind.String ||
                issuerElement.GetString() != (_configuration["Jwt:Issuer"] ?? "CampusBazaarApi") ||
                !payloadMap.TryGetValue("aud", out var audienceElement) ||
                audienceElement.ValueKind != JsonValueKind.String ||
                audienceElement.GetString() != (_configuration["Jwt:Audience"] ?? "CampusBazaarClient"))
            {
                return null;
            }

            long expUnix;
            if (expElement.ValueKind == JsonValueKind.Number && expElement.TryGetInt64(out var numericExpiry))
            {
                expUnix = numericExpiry;
            }
            else if (expElement.ValueKind == JsonValueKind.String && long.TryParse(expElement.GetString(), out var stringExpiry))
            {
                expUnix = stringExpiry;
            }
            else
            {
                return null;
            }

            if (expUnix <= DateTimeOffset.UtcNow.ToUnixTimeSeconds() ||
                string.IsNullOrWhiteSpace(ExtractUserIdFromMap(payloadMap)) ||
                !payloadMap.TryGetValue("role", out var roleElement) ||
                roleElement.ValueKind != JsonValueKind.String ||
                string.IsNullOrWhiteSpace(roleElement.GetString()) ||
                !payloadMap.TryGetValue("status", out var statusElement) ||
                statusElement.ValueKind != JsonValueKind.String ||
                statusElement.GetString() != "Active")
            {
                return null;
            }

            var claims = new List<Claim>();
            foreach (var kvp in payloadMap)
            {
                var value = kvp.Value.ValueKind == JsonValueKind.String
                    ? kvp.Value.GetString()
                    : kvp.Value.ToString();

                if (!string.IsNullOrWhiteSpace(value))
                {
                    claims.Add(new Claim(kvp.Key, value));
                }
            }

            var resolvedUserId = ExtractUserIdFromMap(payloadMap);
            if (!string.IsNullOrWhiteSpace(resolvedUserId))
            {
                if (claims.All(c => c.Type != ClaimTypes.NameIdentifier))
                {
                    claims.Add(new Claim(ClaimTypes.NameIdentifier, resolvedUserId));
                }
                if (claims.All(c => c.Type != "sub"))
                {
                    claims.Add(new Claim("sub", resolvedUserId));
                }
            }

            if (claims.All(c => c.Type != ClaimTypes.Role) &&
                payloadMap.TryGetValue("role", out var roleElem))
            {
                var roleVal = roleElem.GetString();
                if (!string.IsNullOrWhiteSpace(roleVal))
                {
                    claims.Add(new Claim(ClaimTypes.Role, roleVal));
                }
            }

            var identity = new ClaimsIdentity(claims, "Bearer");
            return new ClaimsPrincipal(identity);
        }

        private static string? ExtractUserIdFromMap(Dictionary<string, JsonElement> map)
        {
            string[] keys = { ClaimTypes.NameIdentifier, "nameid", "sub" };
            foreach (var key in keys)
            {
                if (map.TryGetValue(key, out var elem))
                {
                    var val = elem.ValueKind == JsonValueKind.String ? elem.GetString() : elem.ToString();
                    if (!string.IsNullOrWhiteSpace(val))
                    {
                        return val;
                    }
                }
            }

            return null;
        }

        private static string Base64UrlEncode(byte[] input)
        {
            return Convert.ToBase64String(input)
                .TrimEnd('=')
                .Replace('+', '-')
                .Replace('/', '_');
        }

        private static byte[] Base64UrlDecode(string input)
        {
            var output = input.Replace('-', '+').Replace('_', '/');
            switch (output.Length % 4)
            {
                case 2: output += "=="; break;
                case 3: output += "="; break;
            }

            return Convert.FromBase64String(output);
        }
    }
}
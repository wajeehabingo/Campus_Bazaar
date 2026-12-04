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

        public JwtTokenService(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public (string Token, DateTime ExpiresAtUtc) GenerateToken(User user)
        {
            var jwtSection = _configuration.GetSection("Jwt");
            var secret = jwtSection["Key"] ?? "CampusBazaar_Dev_Signing_Key_Change_In_Production_2026!";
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

            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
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

            var jwtSection = _configuration.GetSection("Jwt");
            var secret = jwtSection["Key"] ?? "CampusBazaar_Dev_Signing_Key_Change_In_Production_2026!";

            var signingInput = $"{parts[0]}.{parts[1]}";
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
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

            if (payloadMap == null)
            {
                return null;
            }

            if (payloadMap.TryGetValue("exp", out var expElement))
            {
                long expUnix = 0;
                if (expElement.ValueKind == JsonValueKind.Number && expElement.TryGetInt64(out var numExp))
                {
                    expUnix = numExp;
                }
                else if (expElement.ValueKind == JsonValueKind.String && long.TryParse(expElement.GetString(), out var strExp))
                {
                    expUnix = strExp;
                }

                if (expUnix > 0 && expUnix <= DateTimeOffset.UtcNow.ToUnixTimeSeconds())
                {
                    return null;
                }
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
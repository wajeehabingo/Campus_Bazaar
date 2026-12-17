using System.Data;
using System.Net.Mail;
using System.Text.RegularExpressions;
using Campus_Bazaar_v1.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;

namespace Campus_Bazaar_v1.Services;

public static class AdminProvisioningCommand
{
    private static readonly Regex AdminIdPattern = new(@"^[A-Za-z0-9][A-Za-z0-9._-]{2,19}$", RegexOptions.Compiled);
    private static readonly Regex DepartmentCodePattern = new(@"^[A-Za-z0-9-]{1,10}$", RegexOptions.Compiled);

    public static async Task<int> RunAsync(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            Console.Error.WriteLine("Connection string 'DefaultConnection' is not configured.");
            return 1;
        }

        try
        {
            var name = ReadRequired("Admin full name", 100);
            var adminId = ReadAdminId();
            var email = ReadEmail();
            var departmentCode = ReadDepartmentCode();
            var password = ReadPassword();

            var builder = new SqlConnectionStringBuilder(connectionString);
            Console.WriteLine();
            Console.WriteLine($"Target database: {builder.InitialCatalog} on {builder.DataSource}");
            Console.WriteLine($"New active admin: {adminId} ({email}), department {departmentCode}");
            Console.Write("Type CREATE ADMIN to continue: ");
            if (!string.Equals(Console.ReadLine(), "CREATE ADMIN", StringComparison.Ordinal))
            {
                Console.WriteLine("Cancelled. No database changes were made.");
                return 1;
            }

            await using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync();

            const string schemaSql = @"
                SELECT CASE
                    WHEN OBJECT_ID(N'dbo.Users', N'U') IS NOT NULL
                     AND OBJECT_ID(N'dbo.Departments', N'U') IS NOT NULL
                    THEN 1 ELSE 0 END;";
            await using (var schemaCommand = new SqlCommand(schemaSql, connection))
            {
                if (Convert.ToInt32(await schemaCommand.ExecuteScalarAsync()) != 1)
                {
                    Console.Error.WriteLine("Required dbo.Users or dbo.Departments table is missing. No admin was created.");
                    return 1;
                }
            }

            await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.Serializable);

            const string departmentSql = "SELECT DepartmentId FROM dbo.Departments WHERE UPPER(DepartmentCode) = @DepartmentCode;";
            int departmentId;
            await using (var departmentCommand = new SqlCommand(departmentSql, connection, transaction))
            {
                departmentCommand.Parameters.Add("@DepartmentCode", SqlDbType.NVarChar, 10).Value = departmentCode;
                var result = await departmentCommand.ExecuteScalarAsync();
                if (result is null || result is DBNull)
                {
                    Console.Error.WriteLine($"Department '{departmentCode}' was not found. No admin was created.");
                    return 1;
                }
                departmentId = Convert.ToInt32(result);
            }

            const string duplicateSql = @"
                SELECT COUNT(1)
                FROM dbo.Users WITH (UPDLOCK, HOLDLOCK)
                WHERE UPPER(RegistrationNumber) = @AdminId OR UPPER(Email) = UPPER(@Email);";
            await using (var duplicateCommand = new SqlCommand(duplicateSql, connection, transaction))
            {
                duplicateCommand.Parameters.Add("@AdminId", SqlDbType.NVarChar, 50).Value = adminId;
                duplicateCommand.Parameters.Add("@Email", SqlDbType.NVarChar, 150).Value = email;
                if (Convert.ToInt32(await duplicateCommand.ExecuteScalarAsync()) != 0)
                {
                    Console.Error.WriteLine("That registration number or email already exists. This command never promotes or changes existing accounts.");
                    return 1;
                }
            }

            var user = new User
            {
                FullName = name,
                RegistrationNumber = adminId,
                Email = email,
                Role = "Admin",
                DepartmentId = departmentId,
                AccountStatus = "Active",
                CreatedAt = DateTime.UtcNow
            };
            user.PasswordHash = new PasswordHasher<User>().HashPassword(user, password);

            const string insertSql = @"
                INSERT INTO dbo.Users (FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus, CreatedAt)
                VALUES (@FullName, @RegistrationNumber, @Email, @PasswordHash, N'Admin', @DepartmentId, N'Active', @CreatedAt);";
            await using (var insertCommand = new SqlCommand(insertSql, connection, transaction))
            {
                insertCommand.Parameters.Add("@FullName", SqlDbType.NVarChar, 150).Value = user.FullName;
                insertCommand.Parameters.Add("@RegistrationNumber", SqlDbType.NVarChar, 50).Value = user.RegistrationNumber;
                insertCommand.Parameters.Add("@Email", SqlDbType.NVarChar, 150).Value = user.Email;
                insertCommand.Parameters.Add("@PasswordHash", SqlDbType.NVarChar, 255).Value = user.PasswordHash;
                insertCommand.Parameters.Add("@DepartmentId", SqlDbType.Int).Value = user.DepartmentId;
                insertCommand.Parameters.Add("@CreatedAt", SqlDbType.DateTime2).Value = user.CreatedAt;
                await insertCommand.ExecuteNonQueryAsync();
            }

            await transaction.CommitAsync();
            Console.WriteLine($"Active admin '{adminId}' was created. The password was stored as an ASP.NET Identity hash.");
            return 0;
        }
        catch (SqlException exception)
        {
            Console.Error.WriteLine($"Database operation failed (SQL error {exception.Number}). Verify the target database and schema before retrying.");
            return 1;
        }
        catch (InvalidOperationException exception)
        {
            Console.Error.WriteLine(exception.Message);
            return 1;
        }
        catch (FormatException exception)
        {
            Console.Error.WriteLine(exception.Message);
            return 1;
        }
    }

    public static async Task<int> UpdateCredentialsAsync(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            Console.Error.WriteLine("Connection string 'DefaultConnection' is not configured.");
            return 1;
        }

        try
        {
            var currentAdminId = ReadRequired("Current Admin ID or email", 150);
            var newAdminId = ReadAdminId();
            var newEmail = ReadEmail().ToLowerInvariant();
            var password = ReadPassword();

            var builder = new SqlConnectionStringBuilder(connectionString);
            Console.WriteLine();
            Console.WriteLine($"Target database: {builder.InitialCatalog} on {builder.DataSource}");
            Console.WriteLine($"New Admin ID: {newAdminId}; new email: {newEmail}");
            Console.WriteLine("Only the matching existing active admin's ID, email, and password will change.");
            Console.Write("Type UPDATE ADMIN CREDENTIALS to continue: ");
            if (!string.Equals(Console.ReadLine(), "UPDATE ADMIN CREDENTIALS", StringComparison.Ordinal))
            {
                Console.WriteLine("Cancelled. No database changes were made.");
                return 1;
            }

            await using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync();
            await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.Serializable);

            const string matchCountSql = @"
                SELECT COUNT(1)
                FROM dbo.Users WITH (UPDLOCK, HOLDLOCK)
                WHERE [Role] = N'Admin'
                  AND (UPPER(LTRIM(RTRIM(RegistrationNumber))) = UPPER(LTRIM(RTRIM(@CurrentAdminId)))
                       OR UPPER(LTRIM(RTRIM(Email))) = UPPER(LTRIM(RTRIM(@CurrentAdminId))));";
            await using (var matchCountCommand = new SqlCommand(matchCountSql, connection, transaction))
            {
                matchCountCommand.Parameters.Add("@CurrentAdminId", SqlDbType.NVarChar, 150).Value = currentAdminId;
                if (Convert.ToInt32(await matchCountCommand.ExecuteScalarAsync()) != 1)
                {
                    Console.Error.WriteLine("No unique Admin account matched that ID/email. No changes were made.");
                    return 1;
                }
            }

            const string findAdminSql = @"
                SELECT TOP 1 UserId, FullName, RegistrationNumber, Email, PasswordHash, [Role], DepartmentId, AccountStatus, CreatedAt
                FROM dbo.Users WITH (UPDLOCK, HOLDLOCK)
                WHERE [Role] = N'Admin'
                  AND (UPPER(LTRIM(RTRIM(RegistrationNumber))) = UPPER(LTRIM(RTRIM(@CurrentAdminId)))
                       OR UPPER(LTRIM(RTRIM(Email))) = UPPER(LTRIM(RTRIM(@CurrentAdminId))));";
            User admin;
            await using (var findAdminCommand = new SqlCommand(findAdminSql, connection, transaction))
            {
                findAdminCommand.Parameters.Add("@CurrentAdminId", SqlDbType.NVarChar, 150).Value = currentAdminId;
                await using var reader = await findAdminCommand.ExecuteReaderAsync();
                if (!await reader.ReadAsync())
                {
                    Console.Error.WriteLine("The Admin account could not be read. No changes were made.");
                    return 1;
                }

                admin = new User
                {
                    UserId = reader.GetInt32(0),
                    FullName = reader.GetString(1),
                    RegistrationNumber = reader.GetString(2),
                    Email = reader.GetString(3),
                    PasswordHash = reader.GetString(4),
                    Role = reader.GetString(5),
                    DepartmentId = reader.GetInt32(6),
                    AccountStatus = reader.GetString(7),
                    CreatedAt = reader.GetDateTime(8)
                };
            }

            if (!string.Equals(admin.AccountStatus, "Active", StringComparison.OrdinalIgnoreCase))
            {
                Console.Error.WriteLine("The selected Admin account is not Active. No changes were made.");
                return 1;
            }

            const string duplicateSql = @"
                SELECT COUNT(1)
                FROM dbo.Users WITH (UPDLOCK, HOLDLOCK)
                WHERE UserId <> @UserId
                  AND (UPPER(LTRIM(RTRIM(RegistrationNumber))) = UPPER(@NewAdminId)
                       OR UPPER(LTRIM(RTRIM(Email))) = UPPER(@NewEmail));";
            await using (var duplicateCommand = new SqlCommand(duplicateSql, connection, transaction))
            {
                duplicateCommand.Parameters.Add("@UserId", SqlDbType.Int).Value = admin.UserId;
                duplicateCommand.Parameters.Add("@NewAdminId", SqlDbType.NVarChar, 50).Value = newAdminId;
                duplicateCommand.Parameters.Add("@NewEmail", SqlDbType.NVarChar, 150).Value = newEmail;
                if (Convert.ToInt32(await duplicateCommand.ExecuteScalarAsync()) != 0)
                {
                    Console.Error.WriteLine("The new Admin ID or email is already used by another account. No changes were made.");
                    return 1;
                }
            }

            admin.RegistrationNumber = newAdminId;
            admin.Email = newEmail;
            admin.PasswordHash = new PasswordHasher<User>().HashPassword(admin, password);

            const string updateSql = @"
                UPDATE dbo.Users
                SET RegistrationNumber = @NewAdminId,
                    Email = @NewEmail,
                    PasswordHash = @PasswordHash
                WHERE UserId = @UserId AND [Role] = N'Admin' AND AccountStatus = N'Active';";
            await using (var updateCommand = new SqlCommand(updateSql, connection, transaction))
            {
                updateCommand.Parameters.Add("@NewAdminId", SqlDbType.NVarChar, 50).Value = newAdminId;
                updateCommand.Parameters.Add("@NewEmail", SqlDbType.NVarChar, 150).Value = newEmail;
                updateCommand.Parameters.Add("@PasswordHash", SqlDbType.NVarChar, 255).Value = admin.PasswordHash;
                updateCommand.Parameters.Add("@UserId", SqlDbType.Int).Value = admin.UserId;
                if (await updateCommand.ExecuteNonQueryAsync() != 1)
                {
                    Console.Error.WriteLine("The Admin account changed during the operation. No changes were saved.");
                    return 1;
                }
            }

            await transaction.CommitAsync();
            Console.WriteLine("Admin credentials updated. The password was stored as an ASP.NET Identity hash.");
            return 0;
        }
        catch (SqlException exception) when (exception.Number is 2601 or 2627)
        {
            Console.Error.WriteLine("The new Admin ID or email conflicts with an existing account. No changes were saved.");
            return 1;
        }
        catch (SqlException exception)
        {
            Console.Error.WriteLine($"Database operation failed (SQL error {exception.Number}). Verify the target database and schema before retrying.");
            return 1;
        }
        catch (InvalidOperationException exception)
        {
            Console.Error.WriteLine(exception.Message);
            return 1;
        }
        catch (FormatException exception)
        {
            Console.Error.WriteLine(exception.Message);
            return 1;
        }
    }

    private static string ReadRequired(string label, int maxLength)
    {
        while (true)
        {
            Console.Write($"{label}: ");
            var value = Console.ReadLine()?.Trim();
            if (!string.IsNullOrWhiteSpace(value) && value.Length <= maxLength)
                return value;
            Console.WriteLine($"Enter a value between 1 and {maxLength} characters.");
        }
    }

    private static string ReadAdminId()
    {
        while (true)
        {
            var value = ReadRequired("Admin ID (3-20 letters, digits, dot, underscore or hyphen)", 20);
            if (AdminIdPattern.IsMatch(value))
                return value.ToUpperInvariant();
            Console.WriteLine("That Admin ID format is not valid.");
        }
    }

    private static string ReadEmail()
    {
        while (true)
        {
            var value = ReadRequired("Admin email", 150);
            try
            {
                var address = new MailAddress(value);
                if (string.Equals(address.Address, value, StringComparison.OrdinalIgnoreCase))
                    return value;
            }
            catch (FormatException)
            {
            }
            Console.WriteLine("Enter a valid email address.");
        }
    }

    private static string ReadDepartmentCode()
    {
        while (true)
        {
            var value = ReadRequired("Existing department code", 10).ToUpperInvariant();
            if (DepartmentCodePattern.IsMatch(value))
                return value;
            Console.WriteLine("That department code format is not valid.");
        }
    }

    private static string ReadPassword()
    {
        while (true)
        {
            Console.Write("New password (hidden; 12+ characters, upper/lowercase, digit and symbol): ");
            var password = ReadHidden();
            if (password.Length < 12 || password.Length > 128 ||
                !password.Any(char.IsUpper) || !password.Any(char.IsLower) ||
                !password.Any(char.IsDigit) || !password.Any(character => !char.IsLetterOrDigit(character)))
            {
                Console.WriteLine("Password does not meet the stated requirements.");
                continue;
            }

            Console.Write("Confirm password: ");
            var confirmation = ReadHidden();
            if (string.Equals(password, confirmation, StringComparison.Ordinal))
                return password;
            Console.WriteLine("Passwords did not match. Try again.");
        }
    }

    private static string ReadHidden()
    {
        var value = new List<char>();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
            {
                Console.WriteLine();
                return new string(value.ToArray());
            }

            if (key.Key == ConsoleKey.Backspace)
            {
                if (value.Count > 0)
                    value.RemoveAt(value.Count - 1);
                continue;
            }

            if (!char.IsControl(key.KeyChar) && value.Count < 128)
                value.Add(key.KeyChar);
        }
    }
}

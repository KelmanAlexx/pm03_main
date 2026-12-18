using System;
using System.Threading.Tasks;
using Npgsql;
using VentilationService.Models;

namespace VentilationService.Services
{
    public static class AuthService
    {
        public static async Task<AuthenticatedUser?> AuthenticateAsync(string username, string password)
        {
            AuthenticatedUser? user = null;
            string passwordHash = "";
            string sqlQuery = @"
                SELECT u.id, u.username, u.password_hash, u.role,
                    COALESCE(e.full_name, u.username) AS full_name
                FROM app_users u
                LEFT JOIN employees e ON e.id = u.employee_id
                WHERE lower(u.username) = lower(@username) AND u.is_active = TRUE
                LIMIT 1;";

            using (var conn = new NpgsqlConnection(DBHelper.connectionString))
            {
                await conn.OpenAsync();
                using (var cmd = new NpgsqlCommand(sqlQuery, conn))
                {
                    cmd.Parameters.AddWithValue("username", username);
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        if (await reader.ReadAsync())
                        {
                            user = new AuthenticatedUser();
                            user.Id = Convert.ToInt32(reader[0]);
                            user.Username = reader[1].ToString() ?? "";
                            passwordHash = reader[2].ToString() ?? "";
                            user.Role = reader[3].ToString() ?? "";
                            user.FullName = reader[4].ToString() ?? "";
                        }
                    }
                }
            }

            if (user == null)
            {
                return null;
            }

            if (PasswordSecurity.Verify(password, passwordHash) == false)
            {
                return null;
            }

            return user;
        }

        public static async Task WriteAuditAsync(string username, string action, string entityName, string details)
        {
            await DBHelper.WriteAuditAsync(username, action, entityName, details);
        }
    }
}

using System;
using System.Security.Cryptography;

namespace VentilationService.Services
{
    public static class PasswordSecurity
    {
        private const int Iterations = 150000;

        public static bool Verify(string password, string storedHash)
        {
            try
            {
                string[] parts = storedHash.Split('$');
                int iterations;
                if (parts.Length != 4 || parts[0] != "pbkdf2" || int.TryParse(parts[1], out iterations) == false)
                {
                    return false;
                }

                byte[] salt = Convert.FromBase64String(parts[2]);
                byte[] expected = Convert.FromBase64String(parts[3]);
                byte[] actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
                return CryptographicOperations.FixedTimeEquals(actual, expected);
            }
            catch (FormatException)
            {
                return false;
            }
        }

        public static string Hash(string password)
        {
            byte[] salt = RandomNumberGenerator.GetBytes(16);
            byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, 32);
            return "pbkdf2$" + Iterations + "$" + Convert.ToBase64String(salt) + "$" + Convert.ToBase64String(hash);
        }
    }
}

using System.Security.Cryptography;
using System.Text;

namespace UnderEkat.Api.Application;

/// <summary>
/// Создает случайный токен сессии и вычисляет его хеш для хранения
/// </summary>
public static class SessionToken
{
    public static string Create()
    {
        return Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    }

    public static string Hash(string token)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }
}

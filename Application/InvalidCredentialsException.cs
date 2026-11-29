namespace UnderEkat.Api.Application;

public class InvalidCredentialsException : Exception
{
    public InvalidCredentialsException() : base("Неверный логин или пароль")
    {
    }
}

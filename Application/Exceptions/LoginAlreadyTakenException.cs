namespace UnderEkat.Api.Application.Exceptions;

public class LoginAlreadyTakenException : Exception
{
    public LoginAlreadyTakenException() : base("Логин уже занят")
    {
    }
}

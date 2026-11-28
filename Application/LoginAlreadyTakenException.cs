namespace UnderEkat.Api.Application;

public class LoginAlreadyTakenException : Exception
{
    public LoginAlreadyTakenException() : base("Логин уже занят")
    {
    }
}

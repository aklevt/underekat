namespace UnderEkat.Api.Application.Exceptions;

/// <summary>
/// Повторная оценка места еще недоступна или уже сохранена
/// </summary>
public class PlaceCheckAlreadyExistsException : Exception
{
    public PlaceCheckAlreadyExistsException() : base("Оценка уже сохранена")
    {
    }

    public PlaceCheckAlreadyExistsException(DateTime repeatAvailableAt)
        : base($"Повторно оценить место можно после {repeatAvailableAt:dd.MM.yyyy}")
    {
    }
}

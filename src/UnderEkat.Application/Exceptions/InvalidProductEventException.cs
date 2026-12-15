namespace UnderEkat.Api.Application.Exceptions;

/// <summary>
/// Данные события аналитики нельзя сохранить
/// </summary>
public class InvalidProductEventException()
    : Exception("Некорректные данные события аналитики");

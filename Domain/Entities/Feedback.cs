namespace UnderEkat.Api.Domain.Entities;

public class Feedback
{
    public const int MaxTextLength = 1000;

    public Guid Id { get; private set; }
    public Guid? UserId { get; private set; }
    public string Text { get; private set; }
    public DateTime CreatedAt { get; private set; }

    public Feedback(string? text, Guid? userId)
    {
        var trimmedText = text?.Trim();
        if (string.IsNullOrEmpty(trimmedText))
            throw new ArgumentException("Текст отзыва не может быть пустым", nameof(text));
        if (trimmedText.Length > MaxTextLength)
            throw new ArgumentException("Текст отзыва должен содержать не более 1000 символов", nameof(text));
        if (trimmedText.Contains('\0'))
            throw new ArgumentException("Текст отзыва содержит недопустимый символ", nameof(text));

        Id = Guid.NewGuid();
        UserId = userId;
        Text = trimmedText;
        CreatedAt = DateTime.UtcNow;
    }
}

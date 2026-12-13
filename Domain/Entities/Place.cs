using UnderEkat.Api.Domain.Enums;
using UnderEkat.Api.Domain.ValueObjects;

namespace UnderEkat.Api.Domain.Entities;

public class Place
{
    public Guid Id { get; }
    public Guid AuthorId { get; }
    public DateTime? CreatedAt { get; }
    public string Name { get; private set; }
    public string Description { get; private set; }

    /// <summary>
    /// Адрес или заданный пользователем текстовый ориентир, допустима пустая строка
    /// </summary>
    public string Address { get; private set; }

    public Coordinates Location { get; private set; }
    public PlaceAccess Access { get; private set; }
    public GuardStatus Guard { get; private set; }
    public IReadOnlyList<string> Tags { get; private set; } = [];
    public bool IsPublished { get; private set; }

    /// <summary>
    /// Публикует метку независимо от дальнейшего доступа к подборке
    /// </summary>
    internal void Publish(Guid actorId)
    {
        EnsureCanChange(actorId);
        IsPublished = true;
    }

    public bool IsDeleted { get; private set; }

    /// <summary>
    /// Конструктор для EF Core, используется при чтении места из БД
    /// Его EF Core вызывает и заполняет свойства сохраненными значениями
    /// </summary>
    private Place()
    {
        Name = null!;
        Description = null!;
        Address = null!;
        Location = null!;
    }

    public Place(
        Guid authorId,
        string name,
        string description,
        Coordinates location,
        PlaceAccess access = PlaceAccess.Unknown,
        GuardStatus guard = GuardStatus.Unknown,
        string address = ""
    )
        : this(Guid.NewGuid(), authorId, name, description, location, access, guard, address) { }

    /// <summary>
    /// Создает объект места с заданным id
    /// </summary>
    public Place(
        Guid id,
        Guid authorId,
        string name,
        string description,
        Coordinates location,
        PlaceAccess access = PlaceAccess.Unknown,
        GuardStatus guard = GuardStatus.Unknown,
        string address = ""
    )
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Не указан id места", nameof(id));

        if (authorId == Guid.Empty)
            throw new ArgumentException("Не указан автор места", nameof(authorId));

        ValidateDetails(name, description, location, address);
        ValidateAccess(access, guard);

        Id = id;
        AuthorId = authorId;
        CreatedAt = DateTime.UtcNow;
        Name = name.Trim();
        Description = description;
        Address = address.Trim();
        Location = location;
        Access = access;
        Guard = guard;
    }

    /// <summary>
    /// Изменяет название, описание, адрес и координаты существующего места только от имени автора
    /// При ошибке проверки сохраняет прежние данные
    /// </summary>
    public void Update(
        Guid actorId,
        string name,
        string description,
        Coordinates location,
        string address
    )
    {
        EnsureCanChange(actorId);
        ValidateDetails(name, description, location, address);

        Name = name.Trim();
        Description = description;
        Address = address.Trim();
        Location = location;
    }

    /// <summary>
    /// Изменяет доступность и охраняемость места от имени автора
    /// </summary>
    public void ChangeAccess(Guid actorId, PlaceAccess access, GuardStatus guard)
    {
        EnsureCanChange(actorId);
        ValidateAccess(access, guard);

        Access = access;
        Guard = guard;
    }

    /// <summary>
    /// Заменяет теги места от имени автора, сохраняя первое написание каждого тега
    /// </summary>
    public void ChangeTags(Guid actorId, IReadOnlyList<string> tags)
    {
        EnsureCanChange(actorId);

        if (tags == null)
            throw new ArgumentNullException(nameof(tags), "Не указаны теги места");

        var names = new List<string>();
        foreach (var tag in tags)
        {
            var value = tag?.Trim().TrimStart('#') ?? "";
            var name = string.Join(" ", value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            if (name.Length == 0)
                throw new ArgumentException("Название тега не может быть пустым", nameof(tags));

            if (name.Length > 40)
                throw new ArgumentException("Название тега должно содержать не более 40 символов", nameof(tags));

            if (!names.Contains(name, StringComparer.OrdinalIgnoreCase))
                names.Add(name);
        }

        if (names.Count > 12)
            throw new ArgumentException("Место может содержать не более 12 тегов", nameof(tags));

        Tags = names.AsReadOnly();
    }

    /// <summary>
    /// Проверяет право автора изменять существующее место
    /// </summary>
    private void EnsureCanChange(Guid actorId)
    {
        if (actorId != AuthorId)
            throw new UnauthorizedAccessException("Изменять место может только автор");

        if (IsDeleted)
            throw new InvalidOperationException("Удаленное место нельзя изменять");
    }

    /// <summary>
    /// Проверяет, что место не удалено и доступно пользователю как автору или как опубликованное
    /// </summary>
    public bool IsAvailableTo(Guid userId)
    {
        return !IsDeleted && (AuthorId == userId || IsPublished);
    }

    /// <summary>
    /// Помечает место удаленным только от имени автора, сохраняя сам объект
    /// Повторное удаление автором не меняет состояние
    /// </summary>
    public void Delete(Guid actorId)
    {
        if (actorId != AuthorId)
            throw new UnauthorizedAccessException("Удалять место может только автор");

        IsDeleted = true;
    }

    private static void ValidateAccess(PlaceAccess access, GuardStatus guard)
    {
        if (!Enum.IsDefined(access))
            throw new ArgumentException("Неизвестное значение доступности места", nameof(access));

        if (!Enum.IsDefined(guard))
            throw new ArgumentException("Неизвестное значение охраняемости места", nameof(guard));
    }

    private static void ValidateDetails(
        string name,
        string description,
        Coordinates location,
        string address
    )
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Название места не может быть пустым", nameof(name));

        if (name.Trim().Length > 65)
            throw new ArgumentException(
                "Название должно содержать не более 65 символов",
                nameof(name)
            );

        if (description is null)
            throw new ArgumentNullException(
                nameof(description),
                "Не указано описание места, допустима пустая строка"
            );

        if (description.Length > 1000)
            throw new ArgumentException(
                "Описание должно содержать не более 1000 символов",
                nameof(description)
            );

        if (location is null)
            throw new ArgumentNullException(nameof(location), "Не указаны координаты места");

        if (address is null)
            throw new ArgumentNullException(nameof(address), "Не задан адрес места");
    }
}

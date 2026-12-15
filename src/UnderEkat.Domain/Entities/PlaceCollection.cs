namespace UnderEkat.Api.Domain.Entities;

/// <summary>
/// Обычная подборка, составом которой управляет владелец
/// Хранит ссылки на места по id, не управляет самими местами
/// </summary>
public class PlaceCollection
{
    private readonly List<CollectionPlaceLink> placeLinks = [];

    public Guid Id { get; }
    public Guid OwnerId { get; }
    public string Name { get; private set; }
    public string Description { get; private set; } = "";
    public string Icon { get; private set; } = "📍";
    public string? Tint { get; private set; }
    public bool IsFeatured { get; internal set; }
    public bool IsPublic { get; private set; }
    public bool IsDeleted { get; private set; }
    public IReadOnlyList<CollectionPlaceLink> PlaceLinks { get; }

    /// <summary>
    /// Возвращает id мест, входящих в подборку
    /// </summary>
    public IReadOnlyList<Guid> PlaceIds => placeLinks.Select(link => link.PlaceId).ToArray();

    public PlaceCollection(Guid ownerId, string name)
        : this(Guid.NewGuid(), ownerId, name) { }

    public PlaceCollection(Guid id, Guid ownerId, string name)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Не указан id подборки", nameof(id));

        if (ownerId == Guid.Empty)
            throw new ArgumentException("Не указан владелец подборки", nameof(ownerId));

        Id = id;
        OwnerId = ownerId;
        Name = NormalizeName(name);
        PlaceLinks = placeLinks.AsReadOnly();
    }

    /// <summary>
    /// Изменяет название действующей подборки от имени владельца
    /// </summary>
    public void Rename(Guid actorId, string name)
    {
        EnsureCanChange(actorId);
        Name = NormalizeName(name);
    }

    /// <summary>
    /// Сохраняет переданные поля оформления подборки
    /// </summary>
    public void ChangeAppearance(Guid actorId, string? description, string? icon, string? tint)
    {
        EnsureCanChange(actorId);
        description = description?.Trim();
        icon = icon?.Trim();
        if (description?.Length > 200)
            throw new ArgumentException("Описание подборки должно содержать не более 200 символов", nameof(description));
        if (icon is not null && icon.Length is 0 or > 16)
            throw new ArgumentException("Некорректная иконка подборки", nameof(icon));
        if (tint is not null && (tint.Length != 7 || tint[0] != '#' || !tint.Skip(1).All(Uri.IsHexDigit)))
            throw new ArgumentException("Некорректный формат цвета подборки", nameof(tint));

        Description = description ?? Description;
        Icon = icon ?? Icon;
        Tint = tint ?? Tint;
    }

    /// <summary>
    /// Добавляет ссылку от имени владельца, если ее еще нет в подборке
    /// </summary>
    public void AddPlace(Guid actorId, Guid placeId)
    {
        EnsureCanChange(actorId);

        if (placeId == Guid.Empty)
            throw new ArgumentException("Не указан id места", nameof(placeId));

        if (!placeLinks.Any(link => link.PlaceId == placeId))
            placeLinks.Add(new CollectionPlaceLink(Id, placeId));
    }

    /// <summary>
    /// Убирает ссылку на место от имени владельца, сохраняя само место
    /// </summary>
    public void RemovePlace(Guid actorId, Guid placeId)
    {
        EnsureCanChange(actorId);

        if (placeId == Guid.Empty)
            throw new ArgumentException("Не указан id места", nameof(placeId));

        placeLinks.RemoveAll(link => link.PlaceId == placeId);
    }

    /// <summary>
    /// Помечает подборку удаленной от имени владельца, сохраняя места
    /// </summary>
    public void Delete(Guid actorId)
    {
        if (actorId != OwnerId)
            throw new UnauthorizedAccessException("Удалять подборку может только владелец");

        IsFeatured = false;
        IsDeleted = true;
    }

    /// <summary>
    /// Включает или отключает доступ к подборке по ссылке от имени владельца
    /// </summary>
    public void ChangeVisibility(Guid actorId, bool isPublic)
    {
        EnsureCanChange(actorId);
        IsPublic = isPublic;
        if (!isPublic)
            IsFeatured = false;
    }

    /// <summary>
    /// Публикует неудаленные места владельца подборки, входящие в ее состав
    /// </summary>
    public void PublishOwnerPlaces(IEnumerable<Place> places)
    {
        var placeIds = PlaceIds;
        foreach (var place in places)
        {
            if (place.AuthorId == OwnerId && !place.IsDeleted && placeIds.Contains(place.Id))
                place.Publish(OwnerId);
        }
    }

    /// <summary>
    /// Проверяет название подборки
    /// </summary>
    private static string NormalizeName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Название подборки не может быть пустым", nameof(name));

        var trimmedName = name.Trim();
        if (trimmedName.Length > 55)
            throw new ArgumentException("Название подборки должно содержать не более 55 символов", nameof(name));

        return trimmedName;
    }

    /// <summary>
    /// Проверяет право владельца изменять существующую подборку
    /// </summary>
    private void EnsureCanChange(Guid actorId)
    {
        if (actorId != OwnerId)
            throw new UnauthorizedAccessException("Изменять подборку может только владелец");

        if (IsDeleted)
            throw new InvalidOperationException("Удаленную подборку нельзя изменять");
    }
}

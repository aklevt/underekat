using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Application;

public static class PlaceEditing
{
    /// <summary>
    /// Проверяет, может ли автор или редактор изменить место
    /// </summary>
    public static bool CanEdit(Place place, Guid? userId, bool isEditor)
    {
        return !place.IsDeleted && userId.HasValue
            && (place.AuthorId == userId || (isEditor && place.AuthorId == SystemUsers.UnderEkatId));
    }
}

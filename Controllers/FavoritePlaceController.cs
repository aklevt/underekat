using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UnderEkat.Api.Application;
using UnderEkat.Api.Configuration;
using UnderEkat.Api.Contracts;

namespace UnderEkat.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/places/favorites")]
public class FavoritePlaceController(FavoritePlaceService favorites) : ControllerBase
{
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [EndpointSummary("Получить метки из избранного")]
    public async Task<PlaceResponse[]> GetFavorites(CancellationToken cancellationToken)
    {
        return await favorites.GetFavoritesAsync(User.GetUserId(), cancellationToken);
    }

    [HttpPut("{id:guid}")]
    [EndpointSummary("Добавить метку в избранное")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Save(Guid id, CancellationToken cancellationToken)
    {
        var saved = await favorites.SaveAsync(
            User.GetUserId(), id, ProductAnalytics.ReadVisit(HttpContext), cancellationToken);
        return saved ? NoContent() : NotFound();
    }

    [HttpDelete("{id:guid}")]
    [EndpointSummary("Убрать метку из избранного")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Remove(Guid id, CancellationToken cancellationToken)
    {
        await favorites.RemoveAsync(User.GetUserId(), id, cancellationToken);
        return NoContent();
    }
}

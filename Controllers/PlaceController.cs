using Microsoft.AspNetCore.Mvc;
using UnderEkat.Api.Contracts;
using UnderEkat.Api.Application;

namespace UnderEkat.Api.Controllers;

[ApiController]
[Route("api/v1/places")]
public class PlaceController : ControllerBase
{
    private readonly PublicReadService readService;

    public PlaceController(PublicReadService readService)
    {
        this.readService = readService;
    }

    [HttpGet("{id}", Name = nameof(GetPlace))]
    [EndpointSummary("Получить публичное место по id")]
    [ProducesResponseType<PlaceResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlaceResponse>> GetPlace(Guid id)
    {
        var place = await readService.GetPlaceAsync(id);

        if (place == null)
            return NotFound();

        return Ok(place);
    }

    [HttpGet]
    [EndpointSummary("Получить публичные места с поиском по названию")]
    [ProducesResponseType<PlaceResponse[]>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PlaceResponse[]>> GetAll([FromQuery] string? search)
    {
        return Ok(await readService.GetPlacesAsync(search));
    }
}

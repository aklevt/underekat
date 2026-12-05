using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using UnderEkat.Api.Application;
using UnderEkat.Api.Contracts;

namespace UnderEkat.Api.Controllers;

[ApiController]
[Route("api/v1/tags")]
public class TagController : ControllerBase
{
    private readonly PublicReadService readService;

    public TagController(PublicReadService readService)
    {
        this.readService = readService;
    }

    [HttpGet]
    [EndpointSummary("Получить подсказки тегов по меткам с главной")]
    [ProducesResponseType<TagSuggestionResponse[]>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<TagSuggestionResponse[]>> GetTags(
        [FromQuery, MaxLength(40, ErrorMessage = "Начало названия должно содержать не более 40 символов")] string? prefix,
        [FromQuery, Range(1, 10, ErrorMessage = "Количество подсказок должно быть от 1 до 10")] int limit = 10)
    {
        return Ok(await readService.GetTagsAsync(prefix, limit));
    }
}

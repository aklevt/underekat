using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UnderEkat.Api.Application;
using UnderEkat.Api.Domain.Entities;
using UnderEkat.Api.Domain.Enums;
using UnderEkat.Api.Infrastructure;

namespace UnderEkat.Api.Controllers;

[ApiController]
[Route("api/v1/places/{placeId:guid}/photos")]
public class PlacePhotoController(PlacePhotoService photos, ILogger<PlacePhotoController> logger) : ControllerBase
{
    // Убрать заголовок и его настройку CORS, когда фронтенд будет показывать кнопки фото по праву редактирования метки
    public const string CanEditPhotosHeader = "X-Can-Edit-Photos";

    private Guid? ActorId => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
    private bool IsEditor => User.IsInRole(nameof(UserRole.Editor));

    public record PhotoResponse(Guid Id, string Url, DateTime CreatedAt);

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<PhotoResponse[]>> List(Guid placeId, CancellationToken cancellationToken)
    {
        var place = await photos.FindPlaceAsync(placeId, cancellationToken);
        if (place is null)
            return NotFound();

        var canEdit = PlaceEditing.CanEdit(place, ActorId, IsEditor);
        if (!canEdit && !await photos.IsPlacePublishedAsync(placeId, cancellationToken))
            return NotFound();

        Response.Headers[CanEditPhotosHeader] = canEdit ? "true" : "false";
        var items = await photos.ListAsync(placeId, cancellationToken);
        return Ok(items.Select(ToResponse).ToArray());
    }

    [HttpGet("{photoId:guid}", Name = nameof(GetPhoto))]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetPhoto(Guid placeId, Guid photoId, CancellationToken cancellationToken)
    {
        if (!await CanReadAsync(placeId, cancellationToken))
            return NotFound();

        var photo = await photos.FindAsync(placeId, photoId, cancellationToken);
        if (photo is null)
            return NotFound();

        try
        {
            photos.EnsureStorageMounted();
            var stream = new FileStream(photos.GetPath(photo), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete,
                bufferSize: 65536, useAsync: true);
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return File(stream, photo.ContentType);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return NotFound();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return PhotoStorageUnavailable(exception);
        }
    }

    [Authorize]
    [HttpPost]
    [Consumes("application/octet-stream", "image/jpeg", "image/png")]
    [RequestSizeLimit(PhotoFile.MaxBytes)]
    [ProducesResponseType<PhotoResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<PhotoResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<PhotoResponse>> Upload(Guid placeId, CancellationToken cancellationToken)
    {
        var place = await photos.FindPlaceAsync(placeId, cancellationToken);
        if (place is null)
            return NotFound();
        if (!PlaceEditing.CanEdit(place, ActorId, IsEditor))
            return Forbid();

        try
        {
            var result = await photos.SaveAsync(place, Request.Body, ActorId, dryRun: false, cancellationToken);
            var response = ToResponse(result.Photo);
            if (!result.Added)
                return Ok(response);

            return CreatedAtRoute(nameof(GetPhoto), new { placeId, photoId = result.Photo.Id }, response);
        }
        catch (InvalidDataException exception)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: exception.Message);
        }
        catch (PhotoStorageFullException exception)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: exception.Message);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            if (exception is BadHttpRequestException)
                throw;

            return PhotoStorageUnavailable(exception);
        }
    }

    [Authorize]
    [HttpDelete("{photoId:guid}")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Delete(Guid placeId, Guid photoId, CancellationToken cancellationToken)
    {
        var place = await photos.FindPlaceAsync(placeId, cancellationToken);
        if (place is null)
            return NotFound();
        if (!PlaceEditing.CanEdit(place, ActorId, IsEditor))
            return Forbid();

        var photo = await photos.FindAsync(placeId, photoId, cancellationToken);
        if (photo is null)
            return NotFound();

        try
        {
            await photos.DeleteAsync(photo, cancellationToken);
            return NoContent();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return PhotoStorageUnavailable(exception);
        }
    }

    private ObjectResult PhotoStorageUnavailable(Exception exception)
    {
        logger.LogDebug(exception, "Хранилище фото недоступно");
        return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Хранилище фото недоступно");
    }

    private async Task<bool> CanReadAsync(Guid placeId, CancellationToken cancellationToken)
    {
        var place = await photos.FindPlaceAsync(placeId, cancellationToken);
        return place is not null && (PlaceEditing.CanEdit(place, ActorId, IsEditor)
            || await photos.IsPlacePublishedAsync(placeId, cancellationToken));
    }

    private PhotoResponse ToResponse(PlacePhoto photo)
    {
        var url = Url.RouteUrl(nameof(GetPhoto), new { placeId = photo.PlaceId, photoId = photo.Id })!;
        return new PhotoResponse(photo.Id, url, photo.CreatedAt);
    }
}

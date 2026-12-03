using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Exercise_14.Data;
using Microsoft.AspNetCore.Authorization;

using Exercise.Service;

using Model;



// Controllers/MenuItemPhotosController.cs
[ApiController]
[Route("api/v1/menu-items/{id:int}/photo")]
public class MenuItemPhotosController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IFileStorage _storage;

    public MenuItemPhotosController(AppDbContext db, IFileStorage storage)
    {
        _db = db;
        _storage = storage;
    }

    // Exercise 2, 3, 4, 5, 6, 8: Upload / Replace Menu Item Photo
    [HttpPost]
    [Authorize] // Replace with your restaurant-owner policy if applicable
    [RequestSizeLimit(5 * 1024 * 1024)]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status413PayloadTooLarge)]
    public async Task<IActionResult> UploadPhoto(int id, IFormFile file, CancellationToken ct)
    {
        var menuItem = await _db.MenuItems.FindAsync(new object[] { id }, ct);
        if (menuItem is null)
            return NotFound(new { code = "MENU_ITEM_NOT_FOUND", message = "Menu item not found." });

        // Exercise 2: Restrict to owning restaurant (adjust claim name to match your auth setup)
        var currentRestaurantId = User.FindFirst("restaurant_id")?.Value;
        if (currentRestaurantId != menuItem.RestaurantId.ToString())
            return Forbid();

        await using var stream = file.OpenReadStream();

        // Exercises 3, 4 & 5: Validate size, extension, content-type, and magic bytes
        var failure = await ImageUploadValidator.ValidateAsync(file, stream);
        if (failure is not null)
            return BadRequest(new { code = failure.Code, message = failure.Message });

        // Exercise 8: Capture old path before saving the new one
        var oldPhotoPath = menuItem.PhotoStoragePath;

        // Exercise 6: Save under GUID filename and store original filename separately
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        var newStoragePath = await _storage.SaveAsync(stream, extension, "menu-photos", ct);

        menuItem.PhotoStoragePath = newStoragePath;
        menuItem.PhotoOriginalFileName = Path.GetFileName(file.FileName);
        menuItem.PhotoContentType = file.ContentType;

        await _db.SaveChangesAsync(ct);

        // Exercise 8: Delete old file after DB update succeeds
        if (!string.IsNullOrWhiteSpace(oldPhotoPath))
            await _storage.DeleteAsync(oldPhotoPath, ct);

        // Exercise 6: Return 201 Created with Location header pointing at the read endpoint
        return CreatedAtAction(
            nameof(GetPhoto),
            new { id = menuItem.Id },
            new
            {
                menuItemId = menuItem.Id,
                originalFileName = menuItem.PhotoOriginalFileName,
                contentType = menuItem.PhotoContentType
            });
    }

    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPhoto(int id, CancellationToken ct)
    {
        var menuItem = await _db.MenuItems.FindAsync(new object[] { id }, ct);
        if (menuItem is null || string.IsNullOrWhiteSpace(menuItem.PhotoStoragePath))
            return NotFound(new { code = "PHOTO_NOT_FOUND", message = "Photo not found." });

        var stream = await _storage.OpenReadAsync(menuItem.PhotoStoragePath, ct);
        if (stream is null)
            return NotFound(new { code = "PHOTO_FILE_MISSING", message = "Stored photo file is missing." });

        Response.Headers.CacheControl = "public, max-age=86400";
        return File(stream, menuItem.PhotoContentType ?? "image/jpeg");
    }
}
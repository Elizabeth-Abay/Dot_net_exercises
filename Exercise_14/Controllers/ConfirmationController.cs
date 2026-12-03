using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Authorization;
using Exercise_14.Data;

using Exercise.Service;

// Controllers/CourierConfirmationsController.cs
[ApiController]
[Route("api/v1/orders/{orderId:int}/confirmation-photo")]
[Authorize]
public class CourierConfirmationsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IFileStorage _storage;

    public CourierConfirmationsController(AppDbContext db, IFileStorage storage)
    {
        _db = db;
        _storage = storage;
    }

    [HttpPost]
    [RequestSizeLimit(5 * 1024 * 1024)]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UploadConfirmation(int orderId, IFormFile file, CancellationToken ct)
    {
        var order = await _db.Orders.FindAsync(new object[] { orderId }, ct);
        if (order is null)
            return NotFound(new { code = "ORDER_NOT_FOUND", message = "Order not found." });

        // Verify assigned courier owns this delivery
        var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (order.CourierId != userId)
            return Forbid();

        await using var stream = file.OpenReadStream();
        var failure = await ImageUploadValidator.ValidateAsync(file, stream);
        if (failure is not null)
            return BadRequest(new { code = failure.Code, message = failure.Message });

        var oldPath = order.ConfirmationPhotoPath;
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        var newPath = await _storage.SaveAsync(stream, extension, "courier-confirmations", ct);

        order.ConfirmationPhotoPath = newPath;
        order.ConfirmationOriginalFileName = Path.GetFileName(file.FileName);
        order.ConfirmationContentType = file.ContentType;
        await _db.SaveChangesAsync(ct);

        if (!string.IsNullOrWhiteSpace(oldPath))
            await _storage.DeleteAsync(oldPath, ct);

        Response.Headers.CacheControl = "private, no-store";
        return CreatedAtAction(nameof(GetConfirmation), new { orderId }, new { orderId });
    }

    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetConfirmation(int orderId, CancellationToken ct)
    {
        var order = await _db.Orders.FindAsync(new object[] { orderId }, ct);
        if (order is null || string.IsNullOrWhiteSpace(order.ConfirmationPhotoPath))
            return NotFound(new { code = "CONFIRMATION_NOT_FOUND", message = "Confirmation photo not found." });

        // Restrict read access to the customer, restaurant, or assigned courier
        var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (order.CustomerId != userId && order.CourierId != userId && !User.IsInRole("Admin"))
            return Forbid();

        var stream = await _storage.OpenReadAsync(order.ConfirmationPhotoPath, ct);
        if (stream is null)
            return NotFound(new { code = "CONFIRMATION_FILE_MISSING", message = "Stored file is missing." });

        Response.Headers.CacheControl = "private, no-store";
        return File(stream, order.ConfirmationContentType ?? "image/jpeg");
    }
}
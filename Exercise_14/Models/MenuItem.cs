namespace Model;

public class MenuItem
{
    public int Id { get; set; }
    public int RestaurantId { get; set; }
    // ... existing properties ...
    public string? PhotoStoragePath { get; set; }
    public string? PhotoOriginalFileName { get; set; }
    public string? PhotoContentType { get; set; }
}
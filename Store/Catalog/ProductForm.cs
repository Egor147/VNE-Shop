using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;

/// <summary>Only explicitly editable fields cross the admin form boundary.</summary>
public sealed class ProductForm
{
    public int Id { get; set; }
    public Guid Version { get; set; }
    [Required, StringLength(100)] public string Title { get; set; } = "";
    [StringLength(4000)] public string? Description { get; set; }
    [StringLength(500)] public string? Composition { get; set; }
    [StringLength(100)] public string? Country { get; set; }
    [StringLength(2000)] public string? Care { get; set; }
    [Range(1, 1000000)] public int Price { get; set; }
    [Range(0, 95)] public int Discount { get; set; }
    public bool Active { get; set; }
    public List<string?> Labels { get; set; } = [];
    public List<int?> Quantities { get; set; } = [];
    public List<string> Order { get; set; } = [];
    public List<IFormFile> Uploads { get; set; } = [];

    public StockLevel[] ReadInventory()
    {
        if (Labels.Count != Quantities.Count || Labels.Count is < 1 or > 32)
            throw new InvalidDataException("Укажите от 1 до 32 размеров.");

        var levels = new List<StockLevel>();
        for (var index = 0; index < Labels.Count; index++)
        {
            var size = Labels[index]?.Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(size) && Quantities[index] is null) continue;
            if (size is null || !Regex.IsMatch(size, @"^[\p{L}\d][\p{L}\d ./_-]{0,15}\z") ||
                Quantities[index] is not int quantity || quantity is < 0 or > 99999)
                throw new InvalidDataException("Проверьте размер и остаток от 0 до 99 999.");
            if (levels.Any(level => level.Size == size))
                throw new InvalidDataException("Размеры не должны повторяться.");
            levels.Add(new StockLevel(size, quantity));
        }
        if (levels.Count == 0) throw new InvalidDataException("Добавьте хотя бы один размер.");
        return levels.ToArray();
    }
}

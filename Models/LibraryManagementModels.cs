using System.ComponentModel.DataAnnotations;

namespace LibReserv.Models;

public class LibraryNameInput
{
    [Required(ErrorMessage = "Kütüphane adını girin.")]
    [StringLength(100, ErrorMessage = "Kütüphane adı en fazla 100 karakter olabilir.")]
    [Display(Name = "Kütüphane adı")]
    public string Name { get; set; } = "";
}

public class LibraryCreateInput : LibraryNameInput
{
    [Required(ErrorMessage = "İlk çalışma salonunun adını girin.")]
    [StringLength(100, ErrorMessage = "Salon adı en fazla 100 karakter olabilir.")]
    [Display(Name = "İlk çalışma salonu")]
    public string FirstAreaName { get; set; } = "";
}

public class StudyAreaInput
{
    [Required(ErrorMessage = "Çalışma salonunun adını girin.")]
    [StringLength(100, ErrorMessage = "Salon adı en fazla 100 karakter olabilir.")]
    [Display(Name = "Yeni çalışma salonu")]
    public string AreaName { get; set; } = "";
}

public record LibraryListRow(int Id, string Name, int AreaCount, int SeatCount, bool IsActive);
public record LibraryAreaRow(int Id, string Name, int SeatCount, bool IsActive);
public record LibraryManagementPage(IReadOnlyList<LibraryListRow> Libraries, LibraryCreateInput Input);

public class LibraryDetail : LibraryNameInput
{
    public int Id { get; set; }
    public List<LibraryAreaRow> Areas { get; set; } = [];
    [Display(Name = "Yeni çalışma salonu")]
    public string? AreaName { get; set; }
}

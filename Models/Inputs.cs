using System.ComponentModel.DataAnnotations;

namespace LibReserv.Models;

public class LoginInput
{
    [Required(ErrorMessage = "E-posta adresini girin.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi girin.")]
    [StringLength(254)]
    [Display(Name = "E-posta")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Parolanızı girin.")]
    [StringLength(128)]
    [DataType(DataType.Password)]
    [Display(Name = "Parola")]
    public string Password { get; set; } = "";

    public string? ReturnUrl { get; set; }
}

public class RegisterInput
{
    [Required(ErrorMessage = "Adınızı girin.")]
    [StringLength(80)]
    [Display(Name = "Ad soyad")]
    public string DisplayName { get; set; } = "";

    [Required(ErrorMessage = "E-posta adresini girin.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi girin.")]
    [StringLength(254)]
    [Display(Name = "E-posta")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Parolanızı girin.")]
    [StringLength(128, MinimumLength = 12, ErrorMessage = "Parola 12–128 karakter olmalıdır.")]
    [DataType(DataType.Password)]
    [Display(Name = "Parola")]
    public string Password { get; set; } = "";

    [Required(ErrorMessage = "Parola tekrarını girin.")]
    [Compare(nameof(Password), ErrorMessage = "Parolalar eşleşmiyor.")]
    [DataType(DataType.Password)]
    [Display(Name = "Parola tekrar")]
    public string ConfirmPassword { get; set; } = "";
}

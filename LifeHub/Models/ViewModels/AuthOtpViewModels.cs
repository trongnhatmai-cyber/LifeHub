using System.ComponentModel.DataAnnotations;

namespace LifeHub.Models.ViewModels;

public class VerifyOtpViewModel
{
    public string Email { get; set; } = string.Empty;

    /// <summary>register | reset</summary>
    public string Purpose { get; set; } = "register";

    public int CooldownSecondsRemaining { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập mã OTP gồm 6 chữ số.")]
    [RegularExpression(@"^\d{6}$", ErrorMessage = "Mã OTP phải gồm đúng 6 chữ số.")]
    public string OtpCode { get; set; } = string.Empty;
}

public class ForgotPasswordViewModel
{
    [Required(ErrorMessage = "Vui lòng nhập địa chỉ Gmail.")]
    [EmailAddress(ErrorMessage = "Địa chỉ Gmail không hợp lệ.")]
    [StringLength(254, ErrorMessage = "Email không được dài quá 254 ký tự.")]
    public string Email { get; set; } = string.Empty;
}

public class ResetPasswordViewModel
{
    public string Email { get; set; } = string.Empty;

    public int MinPasswordLength { get; set; } = 8;

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu mới.")]
    [MinLength(8, ErrorMessage = "Mật khẩu mới phải có ít nhất 8 ký tự.")]
    public string NewPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng xác nhận mật khẩu mới.")]
    [Compare(nameof(NewPassword), ErrorMessage = "Mật khẩu xác nhận không khớp.")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

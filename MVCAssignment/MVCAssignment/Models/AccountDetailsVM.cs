using System.ComponentModel.DataAnnotations;

namespace MVCAssignment.Models;

public class AccountDetailsVM
{
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string? ProfilePic { get; set; }
}

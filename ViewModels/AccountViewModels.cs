using System.ComponentModel.DataAnnotations;

namespace EngineeringHub.ViewModels;

public class LoginViewModel
{
    [Required, EmailAddress]
    public string Email { get; set; } = "";

    [Required, DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [Display(Name = "Remember me")]
    public bool RememberMe { get; set; }
}

public class CreatePersonViewModel
{
    [Required, MaxLength(150), Display(Name = "Full name")]
    public string FullName { get; set; } = "";

    [Required, EmailAddress]
    public string Email { get; set; } = "";

    [Required, DataType(DataType.Password), MinLength(8)]
    public string Password { get; set; } = "";

    // Student fields
    [Display(Name = "Student number")]
    public string? StudentNumber { get; set; }
    [Display(Name = "Program")]
    public int ProgramId { get; set; }
    [Display(Name = "Level")]
    public int LevelId { get; set; }

    // Staff fields
    [Display(Name = "Employee number")]
    public string? EmployeeNumber { get; set; }
    [Display(Name = "Department")]
    public int DepartmentId { get; set; }
    public Models.StaffType StaffType { get; set; }
    public string? Title { get; set; }
}

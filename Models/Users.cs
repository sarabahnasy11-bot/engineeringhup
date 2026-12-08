using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace EngineeringHub.Models;

public class ApplicationUser : IdentityUser
{
    [MaxLength(150)]
    public string FullName { get; set; } = "";
    public bool IsActive { get; set; } = true;
}

public class Student
{
    public int Id { get; set; }
    public string UserId { get; set; } = "";
    public ApplicationUser? User { get; set; }

    [Required, MaxLength(30)]
    public string StudentNumber { get; set; } = "";

    public int ProgramId { get; set; }
    public AcademicProgram? Program { get; set; }

    public int CurrentLevelId { get; set; }
    public AcademicLevel? CurrentLevel { get; set; }

    public List<EnrollmentRequest> EnrollmentRequests { get; set; } = new();
    public List<Enrollment> Enrollments { get; set; } = new();
    public List<StudentInvoice> Invoices { get; set; } = new();
}

public class Staff
{
    public int Id { get; set; }
    public string UserId { get; set; } = "";
    public ApplicationUser? User { get; set; }

    [Required, MaxLength(30)]
    public string EmployeeNumber { get; set; } = "";

    public int DepartmentId { get; set; }
    public Department? Department { get; set; }

    public StaffType StaffType { get; set; }

    [MaxLength(50)]
    public string? Title { get; set; }

    public List<OfferingStaff> Offerings { get; set; } = new();
}

using EngineeringHub.Models;

namespace EngineeringHub.ViewModels;

public class DashboardViewModel
{
    // Admin
    public int Departments { get; set; }
    public int Programs { get; set; }
    public int Students { get; set; }
    public int StaffCount { get; set; }
    public int Courses { get; set; }
    public int PendingRequests { get; set; }
    public int PendingGradeApprovals { get; set; }
    public decimal TotalCollected { get; set; }

    // Student
    public decimal? Gpa { get; set; }
    public int ActiveCourses { get; set; }
    public decimal Balance { get; set; }
    public string? ProgramName { get; set; }
    public string? LevelName { get; set; }

    // Staff
    public List<CourseOffering> TeachingOfferings { get; set; } = new();

    public List<Announcement> Announcements { get; set; } = new();
}

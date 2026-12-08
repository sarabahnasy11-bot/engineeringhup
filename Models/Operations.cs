using System.ComponentModel.DataAnnotations;

namespace EngineeringHub.Models;

public class Lab
{
    public int Id { get; set; }
    [Required, MaxLength(20)] public string Code { get; set; } = "";
    [Required, MaxLength(100)] public string Name { get; set; } = "";
    [MaxLength(150)] public string? Location { get; set; }
    public int Capacity { get; set; } = 30;
}

public class Schedule
{
    public int Id { get; set; }
    public int OfferingId { get; set; }
    public CourseOffering? Offering { get; set; }
    public int? SectionId { get; set; }
    public Section? Section { get; set; }
    public int? LabId { get; set; }
    public Lab? Lab { get; set; }
    public DayOfWeek DayOfWeek { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public SessionType SessionType { get; set; }
    [MaxLength(150)] public string? Location { get; set; }
}

public class AttendanceSession
{
    public int Id { get; set; }
    public int OfferingId { get; set; }
    public CourseOffering? Offering { get; set; }
    public int? SectionId { get; set; }
    public Section? Section { get; set; }
    public int? LabId { get; set; }
    public Lab? Lab { get; set; }
    public SessionType SessionType { get; set; }
    public DateTime SessionDate { get; set; } = DateTime.Today;
    public int? CreatedByStaffId { get; set; }
    public List<AttendanceRecord> Records { get; set; } = new();
}

public class AttendanceRecord
{
    public int Id { get; set; }
    public int SessionId { get; set; }
    public AttendanceSession? Session { get; set; }
    public int EnrollmentId { get; set; }
    public Enrollment? Enrollment { get; set; }
    public AttendanceStatus Status { get; set; } = AttendanceStatus.Present;
}

public class Assignment
{
    public int Id { get; set; }
    public int OfferingId { get; set; }
    public CourseOffering? Offering { get; set; }
    [Required, MaxLength(200)] public string Title { get; set; } = "";
    [MaxLength(4000)] public string? Description { get; set; }
    public DateTime Deadline { get; set; } = DateTime.Today.AddDays(7);
    public decimal MaxMark { get; set; } = 10;
    public string? FilePath { get; set; }
    public List<Submission> Submissions { get; set; } = new();
}

public class Submission
{
    public int Id { get; set; }
    public int AssignmentId { get; set; }
    public Assignment? Assignment { get; set; }
    public int StudentId { get; set; }
    public Student? Student { get; set; }
    public string FilePath { get; set; } = "";
    public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;
    public decimal? Mark { get; set; }
    [MaxLength(2000)] public string? Feedback { get; set; }
    public bool IsPublished { get; set; }
}

public class Project
{
    public int Id { get; set; }
    [Required, MaxLength(200)] public string Title { get; set; } = "";
    [MaxLength(4000)] public string? Description { get; set; }
    public ProjectStatus Status { get; set; } = ProjectStatus.Proposed;
    public int SemesterId { get; set; }
    public Semester? Semester { get; set; }
    public List<ProjectMember> Members { get; set; } = new();
    public List<ProjectSupervisor> Supervisors { get; set; } = new();
    public List<ProjectEvaluation> Evaluations { get; set; } = new();
    public List<ProjectDocument> Documents { get; set; } = new();
}

public class ProjectMember
{
    public int ProjectId { get; set; }
    public Project? Project { get; set; }
    public int StudentId { get; set; }
    public Student? Student { get; set; }
    [MaxLength(50)] public string? Role { get; set; }
}

public class ProjectSupervisor
{
    public int ProjectId { get; set; }
    public Project? Project { get; set; }
    public int StaffId { get; set; }
    public Staff? Staff { get; set; }
}

public class ProjectEvaluation
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public Project? Project { get; set; }
    public int EvaluatorStaffId { get; set; }
    public Staff? EvaluatorStaff { get; set; }
    public decimal Mark { get; set; }
    [MaxLength(2000)] public string? Feedback { get; set; }
    public DateTime EvaluatedAt { get; set; } = DateTime.UtcNow;
}

public class ProjectDocument
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public Project? Project { get; set; }
    [Required, MaxLength(200)] public string Title { get; set; } = "";
    public string FilePath { get; set; } = "";
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
}

public class CourseMaterial
{
    public int Id { get; set; }
    public int OfferingId { get; set; }
    public CourseOffering? Offering { get; set; }
    [Required, MaxLength(200)] public string Title { get; set; } = "";
    public string FilePath { get; set; } = "";
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
}

public class Announcement
{
    public int Id { get; set; }
    public string AuthorUserId { get; set; } = "";
    [Required, MaxLength(200)] public string Title { get; set; } = "";
    [Required, MaxLength(4000)] public string Body { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    // Empty = whole faculty
    public int? DepartmentId { get; set; }
    public Department? Department { get; set; }
}

public class Notification
{
    public int Id { get; set; }
    public string UserId { get; set; } = "";
    [Required, MaxLength(500)] public string Message { get; set; } = "";
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class CourseQuestion
{
    public int Id { get; set; }
    public int OfferingId { get; set; }
    public CourseOffering? Offering { get; set; }
    public int StudentId { get; set; }
    public Student? Student { get; set; }
    [Required, MaxLength(2000)] public string Text { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<CourseAnswer> Answers { get; set; } = new();
}

public class CourseAnswer
{
    public int Id { get; set; }
    public int QuestionId { get; set; }
    public CourseQuestion? Question { get; set; }
    public string AnsweredByUserId { get; set; } = "";
    [Required, MaxLength(2000)] public string Text { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

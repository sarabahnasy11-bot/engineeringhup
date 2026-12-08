using System.ComponentModel.DataAnnotations;

namespace EngineeringHub.Models;

public class Course
{
    public int Id { get; set; }

    [Required, MaxLength(20)]
    public string Code { get; set; } = "";

    [Required, MaxLength(200)]
    public string Name { get; set; } = "";

    [MaxLength(2000)]
    public string? Description { get; set; }

    [Range(0.5, 12)]
    public decimal CreditHours { get; set; } = 3;

    public bool IsActive { get; set; } = true;

    public List<ProgramCourse> ProgramCourses { get; set; } = new();
    public List<CoursePrerequisite> Prerequisites { get; set; } = new();
    public List<CourseOffering> Offerings { get; set; } = new();
}

// Join table: which program uses which course, at which level
public class ProgramCourse
{
    public int Id { get; set; }
    public int ProgramId { get; set; }
    public AcademicProgram? Program { get; set; }
    public int CourseId { get; set; }
    public Course? Course { get; set; }
    public int AcademicLevelId { get; set; }
    public AcademicLevel? AcademicLevel { get; set; }
    public int TermNumber { get; set; } = 1;
    public bool IsRequired { get; set; } = true;
}

public class CoursePrerequisite
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public Course? Course { get; set; }
    public int PrerequisiteCourseId { get; set; }
    public Course? PrerequisiteCourse { get; set; }
}

// A course given in a specific semester
public class CourseOffering
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public Course? Course { get; set; }
    public int SemesterId { get; set; }
    public Semester? Semester { get; set; }

    public int Capacity { get; set; } = 60;
    public bool IsRegistrationOpen { get; set; } = true;

    public List<OfferingStaff> Staff { get; set; } = new();
    public List<Section> Sections { get; set; } = new();
    public List<Enrollment> Enrollments { get; set; } = new();
    public List<Assessment> Assessments { get; set; } = new();
    public List<Assignment> Assignments { get; set; } = new();
}

public class OfferingStaff
{
    public int Id { get; set; }
    public int OfferingId { get; set; }
    public CourseOffering? Offering { get; set; }
    public int StaffId { get; set; }
    public Staff? Staff { get; set; }

    // Admin-configurable permissions (matter mostly for TAs)
    public bool CanRecordGrades { get; set; } = true;
    public bool CanRecordAttendance { get; set; } = true;
}

public class Section
{
    public int Id { get; set; }
    public int OfferingId { get; set; }
    public CourseOffering? Offering { get; set; }

    [Required, MaxLength(50)]
    public string Name { get; set; } = "";

    public SessionType Type { get; set; } = SessionType.Section;
    public int Capacity { get; set; } = 30;
}

public class EnrollmentRequest
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public Student? Student { get; set; }
    public int OfferingId { get; set; }
    public CourseOffering? Offering { get; set; }

    public RequestStatus Status { get; set; } = RequestStatus.Pending;
    public DateTime RequestedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReviewedAt { get; set; }

    [MaxLength(500)]
    public string? ReviewNote { get; set; }
}

public class Enrollment
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public Student? Student { get; set; }
    public int OfferingId { get; set; }
    public CourseOffering? Offering { get; set; }

    public EnrollmentStatus Status { get; set; } = EnrollmentStatus.Active;
    public DateTime EnrolledAt { get; set; } = DateTime.UtcNow;

    // Filled by GradingService when grades are published
    public decimal? FinalMark { get; set; }
    [MaxLength(5)]
    public string? LetterGrade { get; set; }
    public decimal? GradePoints { get; set; }
    public bool? IsPassed { get; set; }

    public List<Grade> Grades { get; set; } = new();
    public List<EnrollmentSection> Sections { get; set; } = new();
}

public class EnrollmentSection
{
    public int EnrollmentId { get; set; }
    public Enrollment? Enrollment { get; set; }
    public int SectionId { get; set; }
    public Section? Section { get; set; }
}

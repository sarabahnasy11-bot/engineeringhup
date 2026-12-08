using System.ComponentModel.DataAnnotations;

namespace EngineeringHub.Models;

public class Assessment
{
    public int Id { get; set; }
    public int OfferingId { get; set; }
    public CourseOffering? Offering { get; set; }

    [Required, MaxLength(100)]
    public string Name { get; set; } = "";

    [MaxLength(50)]
    public string AssessmentType { get; set; } = "Quiz";

    public decimal MaxMark { get; set; } = 10;

    // Share of the course total (all weights of one offering should add up to 100)
    public decimal Weight { get; set; } = 10;

    public DateOnly? AssessmentDate { get; set; }
    public AssessmentStatus Status { get; set; } = AssessmentStatus.Draft;

    public List<Grade> Grades { get; set; } = new();
}

public class Grade
{
    public int Id { get; set; }
    public int AssessmentId { get; set; }
    public Assessment? Assessment { get; set; }
    public int EnrollmentId { get; set; }
    public Enrollment? Enrollment { get; set; }

    public decimal Mark { get; set; }
    public string? EnteredByUserId { get; set; }
}

public class GradeChangeHistory
{
    public int Id { get; set; }
    public int GradeId { get; set; }
    public Grade? Grade { get; set; }
    public decimal OldMark { get; set; }
    public decimal NewMark { get; set; }
    public string? ChangedByUserId { get; set; }
    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;
    [MaxLength(300)]
    public string? Reason { get; set; }
}

public class GradingScale
{
    public int Id { get; set; }

    [Required, MaxLength(100)]
    public string Name { get; set; } = "";

    public bool IsActive { get; set; }
    public List<GradePoint> Points { get; set; } = new();
}

public class GradePoint
{
    public int Id { get; set; }
    public int GradingScaleId { get; set; }
    public GradingScale? GradingScale { get; set; }

    [Required, MaxLength(5)]
    public string LetterGrade { get; set; } = "";

    // A mark of at least this percentage earns this letter
    public decimal MinPercent { get; set; }
    public decimal Points { get; set; }
    public bool IsPassing { get; set; } = true;
}

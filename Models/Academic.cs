using System.ComponentModel.DataAnnotations;

namespace EngineeringHub.Models;

public class Department
{
    public int Id { get; set; }

    [Required, MaxLength(10)]
    public string Code { get; set; } = "";

    [Required, MaxLength(150)]
    public string Name { get; set; } = "";

    [MaxLength(1000)]
    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;

    public List<AcademicProgram> Programs { get; set; } = new();
}

public class AcademicProgram
{
    public int Id { get; set; }

    public int DepartmentId { get; set; }
    public Department? Department { get; set; }

    [Required, MaxLength(150)]
    public string Name { get; set; } = "";

    [Required, MaxLength(10)]
    public string Code { get; set; } = "";

    [MaxLength(50)]
    public string DegreeType { get; set; } = "Bachelor";

    [Range(1, 10)]
    public int DurationYears { get; set; } = 5;

    [MaxLength(1000)]
    public string? Description { get; set; }

    public List<AcademicLevel> Levels { get; set; } = new();
    public List<Student> Students { get; set; } = new();
    public List<ProgramCourse> ProgramCourses { get; set; } = new();
}

public class AcademicLevel
{
    public int Id { get; set; }
    public int ProgramId { get; set; }
    public AcademicProgram? Program { get; set; }

    public int LevelNumber { get; set; }

    [Required, MaxLength(50)]
    public string Name { get; set; } = "";
}

public class AcademicYear
{
    public int Id { get; set; }

    [Required, MaxLength(20)]
    public string Name { get; set; } = "";   // e.g. 2026/2027

    public bool IsCurrent { get; set; }
    public List<Semester> Semesters { get; set; } = new();
}

public class Semester
{
    public int Id { get; set; }
    public int AcademicYearId { get; set; }
    public AcademicYear? AcademicYear { get; set; }

    [Required, MaxLength(50)]
    public string Name { get; set; } = "";   // e.g. Fall

    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public bool IsCurrent { get; set; }
}

using EngineeringHub.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace EngineeringHub.Data;

// DbContext = the bridge between your C# classes and the SQL Server database.
// Every DbSet<T> below becomes one table.
public class AppDbContext : IdentityDbContext<ApplicationUser>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Student> Students => Set<Student>();
    public DbSet<Staff> Staff => Set<Staff>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<AcademicProgram> AcademicPrograms => Set<AcademicProgram>();
    public DbSet<AcademicLevel> AcademicLevels => Set<AcademicLevel>();
    public DbSet<AcademicYear> AcademicYears => Set<AcademicYear>();
    public DbSet<Semester> Semesters => Set<Semester>();

    public DbSet<Course> Courses => Set<Course>();
    public DbSet<ProgramCourse> ProgramCourses => Set<ProgramCourse>();
    public DbSet<CoursePrerequisite> CoursePrerequisites => Set<CoursePrerequisite>();
    public DbSet<CourseOffering> CourseOfferings => Set<CourseOffering>();
    public DbSet<OfferingStaff> OfferingStaff => Set<OfferingStaff>();
    public DbSet<Section> Sections => Set<Section>();
    public DbSet<EnrollmentRequest> EnrollmentRequests => Set<EnrollmentRequest>();
    public DbSet<Enrollment> Enrollments => Set<Enrollment>();
    public DbSet<EnrollmentSection> EnrollmentSections => Set<EnrollmentSection>();

    public DbSet<Assessment> Assessments => Set<Assessment>();
    public DbSet<Grade> Grades => Set<Grade>();
    public DbSet<GradeChangeHistory> GradeChangeHistories => Set<GradeChangeHistory>();
    public DbSet<GradingScale> GradingScales => Set<GradingScale>();
    public DbSet<GradePoint> GradePoints => Set<GradePoint>();

    public DbSet<Lab> Labs => Set<Lab>();
    public DbSet<Schedule> Schedules => Set<Schedule>();
    public DbSet<AttendanceSession> AttendanceSessions => Set<AttendanceSession>();
    public DbSet<AttendanceRecord> AttendanceRecords => Set<AttendanceRecord>();

    public DbSet<FeeStructure> FeeStructures => Set<FeeStructure>();
    public DbSet<StudentInvoice> StudentInvoices => Set<StudentInvoice>();
    public DbSet<InvoiceInstallment> InvoiceInstallments => Set<InvoiceInstallment>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<PaymentTransaction> PaymentTransactions => Set<PaymentTransaction>();

    public DbSet<Project> Projects => Set<Project>();
    public DbSet<ProjectMember> ProjectMembers => Set<ProjectMember>();
    public DbSet<ProjectSupervisor> ProjectSupervisors => Set<ProjectSupervisor>();
    public DbSet<ProjectEvaluation> ProjectEvaluations => Set<ProjectEvaluation>();
    public DbSet<ProjectDocument> ProjectDocuments => Set<ProjectDocument>();
    public DbSet<Assignment> Assignments => Set<Assignment>();
    public DbSet<Submission> Submissions => Set<Submission>();

    public DbSet<CourseMaterial> CourseMaterials => Set<CourseMaterial>();
    public DbSet<Announcement> Announcements => Set<Announcement>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<CourseQuestion> CourseQuestions => Set<CourseQuestion>();
    public DbSet<CourseAnswer> CourseAnswers => Set<CourseAnswer>();

    // Every decimal column (money and marks) gets 2 decimal places
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<decimal>().HavePrecision(18, 2);
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        // Composite keys for join tables
        b.Entity<EnrollmentSection>().HasKey(x => new { x.EnrollmentId, x.SectionId });
        b.Entity<ProjectMember>().HasKey(x => new { x.ProjectId, x.StudentId });
        b.Entity<ProjectSupervisor>().HasKey(x => new { x.ProjectId, x.StaffId });

        // Unique constraints
        b.Entity<Department>().HasIndex(x => x.Code).IsUnique();
        b.Entity<AcademicProgram>().HasIndex(x => x.Code).IsUnique();
        b.Entity<AcademicLevel>().HasIndex(x => new { x.ProgramId, x.LevelNumber }).IsUnique();
        b.Entity<Course>().HasIndex(x => x.Code).IsUnique();
        b.Entity<Student>().HasIndex(x => x.StudentNumber).IsUnique();
        b.Entity<Student>().HasIndex(x => x.UserId).IsUnique();
        b.Entity<Staff>().HasIndex(x => x.EmployeeNumber).IsUnique();
        b.Entity<Staff>().HasIndex(x => x.UserId).IsUnique();
        b.Entity<ProgramCourse>().HasIndex(x => new { x.ProgramId, x.CourseId }).IsUnique();
        b.Entity<CoursePrerequisite>().HasIndex(x => new { x.CourseId, x.PrerequisiteCourseId }).IsUnique();
        b.Entity<CourseOffering>().HasIndex(x => new { x.CourseId, x.SemesterId }).IsUnique();
        b.Entity<OfferingStaff>().HasIndex(x => new { x.OfferingId, x.StaffId }).IsUnique();
        b.Entity<Enrollment>().HasIndex(x => new { x.StudentId, x.OfferingId }).IsUnique();
        b.Entity<Grade>().HasIndex(x => new { x.AssessmentId, x.EnrollmentId }).IsUnique();
        b.Entity<AttendanceRecord>().HasIndex(x => new { x.SessionId, x.EnrollmentId }).IsUnique();
        b.Entity<Submission>().HasIndex(x => new { x.AssignmentId, x.StudentId }).IsUnique();
        b.Entity<StudentInvoice>().HasIndex(x => x.InvoiceNumber).IsUnique();
        b.Entity<PaymentTransaction>().HasIndex(x => x.ProviderReference).IsUnique();
        b.Entity<Lab>().HasIndex(x => x.Code).IsUnique();

        // Two foreign keys from the same table to Course: be explicit
        b.Entity<CoursePrerequisite>().HasOne(x => x.Course).WithMany(c => c.Prerequisites)
            .HasForeignKey(x => x.CourseId);
        b.Entity<CoursePrerequisite>().HasOne(x => x.PrerequisiteCourse).WithMany()
            .HasForeignKey(x => x.PrerequisiteCourseId);

        // No cascade deletes on our own tables (SQL Server forbids multiple cascade paths,
        // and we never want grades/payments deleted silently).
        foreach (var fk in b.Model.GetEntityTypes()
                     .Where(e => e.ClrType.Namespace == "EngineeringHub.Models")
                     .SelectMany(e => e.GetForeignKeys()))
        {
            fk.DeleteBehavior = DeleteBehavior.Restrict;
        }
    }
}

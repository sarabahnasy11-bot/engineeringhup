using EngineeringHub.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EngineeringHub.Data;

// Runs at every start-up. It only adds data that is missing, so it is safe to run again.
public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<AppDbContext>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();

        await db.Database.MigrateAsync();

        // ----- Roles -----
        foreach (var role in Roles.All)
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));

        // ----- Departments and programs -----
        if (!await db.Departments.AnyAsync())
        {
            var departments = new[]
            {
                new Department { Code = "CE",  Name = "Computer Engineering" },
                new Department { Code = "EE",  Name = "Electrical Engineering" },
                new Department { Code = "ME",  Name = "Mechanical Engineering" },
                new Department { Code = "CVE", Name = "Civil Engineering" },
                new Department { Code = "ARC", Name = "Architecture" },
                new Department { Code = "COM", Name = "Communications Engineering" },
            };
            db.Departments.AddRange(departments);
            await db.SaveChangesAsync();

            // Sample programs. The administrator can change all of this from the website.
            var programs = new[]
            {
                new AcademicProgram { DepartmentId = departments[0].Id, Code = "CE-BSC", Name = "Computer Engineering", DurationYears = 5 },
                new AcademicProgram { DepartmentId = departments[0].Id, Code = "SWE-BSC", Name = "Software Engineering", DurationYears = 4 },
                new AcademicProgram { DepartmentId = departments[1].Id, Code = "EE-BSC", Name = "Electrical Engineering", DurationYears = 5 },
                new AcademicProgram { DepartmentId = departments[2].Id, Code = "ME-BSC", Name = "Mechanical Engineering", DurationYears = 5 },
                new AcademicProgram { DepartmentId = departments[3].Id, Code = "CVE-BSC", Name = "Civil Engineering", DurationYears = 5 },
                new AcademicProgram { DepartmentId = departments[4].Id, Code = "ARC-BSC", Name = "Architecture", DurationYears = 5 },
                new AcademicProgram { DepartmentId = departments[5].Id, Code = "COM-BSC", Name = "Communications Engineering", DurationYears = 5 },
            };
            db.AcademicPrograms.AddRange(programs);
            await db.SaveChangesAsync();

            foreach (var p in programs)
                for (var i = 1; i <= p.DurationYears; i++)
                    db.AcademicLevels.Add(new AcademicLevel { ProgramId = p.Id, LevelNumber = i, Name = $"Level {i}" });
            await db.SaveChangesAsync();
        }

        // ----- Academic year and semesters -----
        if (!await db.AcademicYears.AnyAsync())
        {
            var year = new AcademicYear { Name = "2026/2027", IsCurrent = true };
            year.Semesters.Add(new Semester { Name = "Fall", StartDate = new DateOnly(2026, 9, 20), EndDate = new DateOnly(2027, 1, 15), IsCurrent = true });
            year.Semesters.Add(new Semester { Name = "Spring", StartDate = new DateOnly(2027, 2, 15), EndDate = new DateOnly(2027, 6, 10) });
            db.AcademicYears.Add(year);
            await db.SaveChangesAsync();
        }

        // ----- Grading scale -----
        // SAMPLE ONLY. These numbers are NOT your faculty's regulations.
        // The admin must replace them (menu: Grading Scale) with the official ones.
        if (!await db.GradingScales.AnyAsync())
        {
            var scale = new GradingScale { Name = "Sample scale - replace with faculty rules", IsActive = true };
            scale.Points.Add(new GradePoint { LetterGrade = "A", MinPercent = 90, Points = 4.0m });
            scale.Points.Add(new GradePoint { LetterGrade = "B", MinPercent = 80, Points = 3.0m });
            scale.Points.Add(new GradePoint { LetterGrade = "C", MinPercent = 70, Points = 2.0m });
            scale.Points.Add(new GradePoint { LetterGrade = "D", MinPercent = 60, Points = 1.0m });
            scale.Points.Add(new GradePoint { LetterGrade = "F", MinPercent = 0, Points = 0.0m, IsPassing = false });
            db.GradingScales.Add(scale);
            await db.SaveChangesAsync();
        }

        // ----- Sample labs -----
        if (!await db.Labs.AnyAsync())
        {
            db.Labs.Add(new Lab { Code = "LAB-1", Name = "Computer Lab 1", Location = "Building A", Capacity = 30 });
            db.Labs.Add(new Lab { Code = "LAB-2", Name = "Electronics Lab", Location = "Building B", Capacity = 25 });
            await db.SaveChangesAsync();
        }

        // ----- Users (development passwords: change them!) -----
        var admin = await CreateUser(userManager, "admin@engineeringhub.local", "System Administrator", "Admin@12345", Roles.Admin);

        var ceDept = await db.Departments.FirstAsync(d => d.Code == "CE");

        if (!await db.Staff.AnyAsync())
        {
            var doctorUser = await CreateUser(userManager, "doctor@engineeringhub.local", "Dr. Demo Doctor", "Doctor@12345", Roles.Doctor);
            var taUser = await CreateUser(userManager, "ta@engineeringhub.local", "Demo Teaching Assistant", "Ta@123456", Roles.TA);
            db.Staff.Add(new Staff { UserId = doctorUser.Id, EmployeeNumber = "D-0001", DepartmentId = ceDept.Id, StaffType = StaffType.Doctor, Title = "Doctor" });
            db.Staff.Add(new Staff { UserId = taUser.Id, EmployeeNumber = "T-0001", DepartmentId = ceDept.Id, StaffType = StaffType.TA, Title = "Teaching Assistant" });
            await db.SaveChangesAsync();
        }

        if (!await db.Students.AnyAsync())
        {
            var program = await db.AcademicPrograms.FirstAsync(p => p.Code == "CE-BSC");
            var level1 = await db.AcademicLevels.FirstAsync(l => l.ProgramId == program.Id && l.LevelNumber == 1);
            var studentUser = await CreateUser(userManager, "student@engineeringhub.local", "Demo Student", "Student@12345", Roles.Student);
            db.Students.Add(new Student { UserId = studentUser.Id, StudentNumber = "S-0001", ProgramId = program.Id, CurrentLevelId = level1.Id });
            await db.SaveChangesAsync();
        }

        // ----- Sample courses and offerings -----
        if (!await db.Courses.AnyAsync())
        {
            var prog1 = new Course { Code = "CSE101", Name = "Programming 1", CreditHours = 3 };
            var prog2 = new Course { Code = "CSE102", Name = "Programming 2", CreditHours = 3 };
            var math1 = new Course { Code = "MTH101", Name = "Mathematics 1", CreditHours = 3 };
            db.Courses.AddRange(prog1, prog2, math1);
            await db.SaveChangesAsync();

            db.CoursePrerequisites.Add(new CoursePrerequisite { CourseId = prog2.Id, PrerequisiteCourseId = prog1.Id });

            var program = await db.AcademicPrograms.FirstAsync(p => p.Code == "CE-BSC");
            var level1 = await db.AcademicLevels.FirstAsync(l => l.ProgramId == program.Id && l.LevelNumber == 1);
            foreach (var c in new[] { prog1, math1 })
                db.ProgramCourses.Add(new ProgramCourse { ProgramId = program.Id, CourseId = c.Id, AcademicLevelId = level1.Id, TermNumber = 1 });
            db.ProgramCourses.Add(new ProgramCourse { ProgramId = program.Id, CourseId = prog2.Id, AcademicLevelId = level1.Id, TermNumber = 2 });

            var semester = await db.Semesters.FirstAsync(s => s.IsCurrent);
            var doctor = await db.Staff.FirstAsync(s => s.StaffType == StaffType.Doctor);
            var ta = await db.Staff.FirstAsync(s => s.StaffType == StaffType.TA);
            foreach (var c in new[] { prog1, math1 })
            {
                var offering = new CourseOffering { CourseId = c.Id, SemesterId = semester.Id, Capacity = 60 };
                offering.Staff.Add(new OfferingStaff { StaffId = doctor.Id });
                offering.Staff.Add(new OfferingStaff { StaffId = ta.Id, CanRecordGrades = false, CanRecordAttendance = true });
                offering.Sections.Add(new Section { Name = "Lecture Group A", Type = SessionType.Lecture, Capacity = 60 });
                offering.Sections.Add(new Section { Name = "Section 1", Type = SessionType.Section, Capacity = 30 });
                db.CourseOfferings.Add(offering);
            }
            await db.SaveChangesAsync();
        }
    }

    private static async Task<ApplicationUser> CreateUser(UserManager<ApplicationUser> um, string email, string fullName, string password, string role)
    {
        var user = await um.FindByEmailAsync(email);
        if (user != null) return user;
        user = new ApplicationUser { UserName = email, Email = email, FullName = fullName, EmailConfirmed = true };
        var result = await um.CreateAsync(user, password);
        if (!result.Succeeded)
            throw new Exception("Could not create user " + email + ": " + string.Join("; ", result.Errors.Select(e => e.Description)));
        await um.AddToRoleAsync(user, role);
        return user;
    }
}

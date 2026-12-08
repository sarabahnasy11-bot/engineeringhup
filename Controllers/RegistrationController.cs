using EngineeringHub.Data;
using EngineeringHub.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace EngineeringHub.Controllers;

[Authorize]
public class RegistrationController : AppController
{
    public RegistrationController(AppDbContext db) : base(db) { }

    // Returns an error message, or null if the student may register for the offering.
    private async Task<string?> CheckRegistrationAsync(Student student, CourseOffering offering)
    {
        if (!offering.IsRegistrationOpen) return "Registration is closed for this course.";

        if (await Db.Enrollments.AnyAsync(e => e.StudentId == student.Id && e.OfferingId == offering.Id && e.Status == EnrollmentStatus.Active))
            return "You are already registered in this course.";

        var activeCount = await Db.Enrollments.CountAsync(e => e.OfferingId == offering.Id && e.Status == EnrollmentStatus.Active);
        if (activeCount >= offering.Capacity) return "This course is full.";

        // Every prerequisite must have been passed (in any earlier semester)
        var prerequisites = await Db.CoursePrerequisites.Include(p => p.PrerequisiteCourse)
            .Where(p => p.CourseId == offering.CourseId).ToListAsync();
        foreach (var pre in prerequisites)
        {
            var passed = await Db.Enrollments.AnyAsync(e => e.StudentId == student.Id
                && e.Offering!.CourseId == pre.PrerequisiteCourseId && e.IsPassed == true);
            if (!passed) return $"Prerequisite not passed yet: {pre.PrerequisiteCourse?.Code} {pre.PrerequisiteCourse?.Name}.";
        }
        return null;
    }

    // ================= STUDENT =================
    [Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> Index()
    {
        var student = await GetStudentAsync();
        if (student == null) return NotFound();

        var semester = await Db.Semesters.FirstOrDefaultAsync(s => s.IsCurrent);
        var planCourseIds = await Db.ProgramCourses.Where(p => p.ProgramId == student.ProgramId).Select(p => p.CourseId).ToListAsync();

        var offerings = semester == null ? new List<CourseOffering>() : await Db.CourseOfferings
            .Include(o => o.Course).Include(o => o.Enrollments)
            .Include(o => o.Staff).ThenInclude(s => s.Staff).ThenInclude(s => s!.User)
            .Where(o => o.SemesterId == semester.Id && planCourseIds.Contains(o.CourseId))
            .OrderBy(o => o.Course!.Code).ToListAsync();

        ViewBag.Enrolled = await Db.Enrollments.Where(e => e.StudentId == student.Id && e.Status == EnrollmentStatus.Active).Select(e => e.OfferingId).ToListAsync();
        ViewBag.Pending = await Db.EnrollmentRequests.Where(r => r.StudentId == student.Id && r.Status == RequestStatus.Pending).Select(r => r.OfferingId).ToListAsync();
        ViewBag.Requests = await Db.EnrollmentRequests.Include(r => r.Offering).ThenInclude(o => o!.Course)
            .Where(r => r.StudentId == student.Id).OrderByDescending(r => r.RequestedAt).Take(15).ToListAsync();
        ViewBag.SemesterName = semester?.Name;
        return View(offerings);
    }

    [HttpPost, Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> RequestCourse(int offeringId)
    {
        var student = await GetStudentAsync();
        var offering = await Db.CourseOfferings.FindAsync(offeringId);
        if (student == null || offering == null) return NotFound();

        // The course must belong to the student's own program plan
        if (!await Db.ProgramCourses.AnyAsync(p => p.ProgramId == student.ProgramId && p.CourseId == offering.CourseId))
        { FlashError("This course is not part of your program plan."); return RedirectToAction(nameof(Index)); }

        if (await Db.EnrollmentRequests.AnyAsync(r => r.StudentId == student.Id && r.OfferingId == offeringId && r.Status == RequestStatus.Pending))
        { FlashError("You already have a pending request for this course."); return RedirectToAction(nameof(Index)); }

        var error = await CheckRegistrationAsync(student, offering);
        if (error != null) { FlashError(error); return RedirectToAction(nameof(Index)); }

        Db.EnrollmentRequests.Add(new EnrollmentRequest { StudentId = student.Id, OfferingId = offeringId });
        await Db.SaveChangesAsync();
        Flash("Request sent. It stays Pending until the administration reviews it.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> CancelRequest(int id)
    {
        var student = await GetStudentAsync();
        var request = await Db.EnrollmentRequests.FirstOrDefaultAsync(r => r.Id == id && r.StudentId == student!.Id);
        if (request == null) return NotFound();
        if (request.Status == RequestStatus.Pending)
        {
            request.Status = RequestStatus.Cancelled;
            await Db.SaveChangesAsync();
            Flash("Request cancelled.");
        }
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> MyCourses()
    {
        var student = await GetStudentAsync();
        if (student == null) return NotFound();
        var list = await Db.Enrollments
            .Include(e => e.Offering).ThenInclude(o => o!.Course)
            .Include(e => e.Offering).ThenInclude(o => o!.Semester)
            .Include(e => e.Offering).ThenInclude(o => o!.Staff).ThenInclude(s => s.Staff).ThenInclude(s => s!.User)
            .Where(e => e.StudentId == student.Id && e.Status == EnrollmentStatus.Active)
            .OrderByDescending(e => e.Offering!.SemesterId).ToListAsync();
        return View(list);
    }

    // ================= ADMIN =================
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Requests()
    {
        var requests = await Db.EnrollmentRequests
            .Include(r => r.Student).ThenInclude(s => s!.User)
            .Include(r => r.Offering).ThenInclude(o => o!.Course)
            .OrderBy(r => r.Status).ThenByDescending(r => r.RequestedAt).Take(100).ToListAsync();
        return View(requests);
    }

    [HttpPost, Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Approve(int id)
    {
        var request = await Db.EnrollmentRequests.Include(r => r.Student).Include(r => r.Offering).ThenInclude(o => o!.Course)
            .FirstOrDefaultAsync(r => r.Id == id);
        if (request == null) return NotFound();
        if (request.Status != RequestStatus.Pending) { FlashError("Only pending requests can be approved."); return RedirectToAction(nameof(Requests)); }

        var error = await CheckRegistrationAsync(request.Student!, request.Offering!);
        if (error != null) { FlashError("Cannot approve: " + error); return RedirectToAction(nameof(Requests)); }

        await CreateEnrollmentAsync(request.StudentId, request.OfferingId);
        request.Status = RequestStatus.Approved;
        request.ReviewedAt = DateTime.UtcNow;
        Notify(request.Student!.UserId, $"Your registration in {request.Offering!.Course!.Code} was approved.");
        await Db.SaveChangesAsync();
        Flash("Request approved and the student is enrolled.");
        return RedirectToAction(nameof(Requests));
    }

    [HttpPost, Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Reject(int id, string? note)
    {
        var request = await Db.EnrollmentRequests.Include(r => r.Student).Include(r => r.Offering).ThenInclude(o => o!.Course)
            .FirstOrDefaultAsync(r => r.Id == id);
        if (request == null) return NotFound();
        if (request.Status != RequestStatus.Pending) { FlashError("Only pending requests can be rejected."); return RedirectToAction(nameof(Requests)); }

        request.Status = RequestStatus.Rejected;
        request.ReviewedAt = DateTime.UtcNow;
        request.ReviewNote = note;
        Notify(request.Student!.UserId, $"Your registration in {request.Offering!.Course!.Code} was rejected." + (string.IsNullOrWhiteSpace(note) ? "" : " Note: " + note));
        await Db.SaveChangesAsync();
        Flash("Request rejected.");
        return RedirectToAction(nameof(Requests));
    }

    // Admin registers a student directly
    [HttpGet, Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> AdminEnroll()
    {
        await LoadAdminEnrollLists();
        return View();
    }

    [HttpPost, Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> AdminEnroll(int studentId, int offeringId)
    {
        var student = await Db.Students.FindAsync(studentId);
        var offering = await Db.CourseOfferings.Include(o => o.Course).FirstOrDefaultAsync(o => o.Id == offeringId);
        if (student == null || offering == null) return NotFound();

        var error = await CheckRegistrationAsync(student, offering);
        if (error != null) { FlashError(error); await LoadAdminEnrollLists(); return View(); }

        await CreateEnrollmentAsync(studentId, offeringId);
        Notify(student.UserId, $"You were registered in {offering.Course!.Code} by the administration.");
        await Db.SaveChangesAsync();
        Flash("Student registered.");
        return RedirectToAction(nameof(Requests));
    }

    private async Task LoadAdminEnrollLists()
    {
        var students = await Db.Students.Include(s => s.User).OrderBy(s => s.StudentNumber).ToListAsync();
        ViewBag.Students = new SelectList(students.Select(s => new { s.Id, Name = s.StudentNumber + " - " + s.User!.FullName }), "Id", "Name");
        var offerings = await Db.CourseOfferings.Include(o => o.Course).Include(o => o.Semester).OrderByDescending(o => o.SemesterId).ThenBy(o => o.Course!.Code).ToListAsync();
        ViewBag.Offerings = new SelectList(offerings.Select(o => new { o.Id, Name = o.Course!.Code + " - " + o.Course.Name + " (" + o.Semester!.Name + ")" }), "Id", "Name");
    }

    // Creates the enrollment; re-activates an old withdrawn one if it exists (unique constraint).
    private async Task CreateEnrollmentAsync(int studentId, int offeringId)
    {
        var existing = await Db.Enrollments.FirstOrDefaultAsync(e => e.StudentId == studentId && e.OfferingId == offeringId);
        if (existing != null) { existing.Status = EnrollmentStatus.Active; existing.EnrolledAt = DateTime.UtcNow; }
        else Db.Enrollments.Add(new Enrollment { StudentId = studentId, OfferingId = offeringId });
    }
}

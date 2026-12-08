using EngineeringHub.Data;
using EngineeringHub.Models;
using EngineeringHub.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EngineeringHub.Controllers;

[Authorize]
public class AssignmentsController : AppController
{
    private readonly FileStorage _files;
    public AssignmentsController(AppDbContext db, FileStorage files) : base(db) { _files = files; }
    private const string StaffOrAdmin = "Admin,Doctor,TA";

    private async Task<bool> CanManageAsync(int offeringId) =>
        User.IsInRole(Roles.Admin) || await GetAssignmentAsync(offeringId) != null;

    // ================= STAFF =================
    [Authorize(Roles = StaffOrAdmin)]
    public async Task<IActionResult> StaffIndex()
    {
        var query = Db.CourseOfferings.Include(o => o.Course).Include(o => o.Semester).Include(o => o.Assignments).AsQueryable();
        if (!User.IsInRole(Roles.Admin))
        {
            var staff = await GetStaffAsync();
            if (staff == null) return NotFound();
            query = query.Where(o => o.Staff.Any(s => s.StaffId == staff.Id));
        }
        return View(await query.OrderByDescending(o => o.SemesterId).ThenBy(o => o.Course!.Code).ToListAsync());
    }

    [Authorize(Roles = StaffOrAdmin)]
    public async Task<IActionResult> List(int offeringId)
    {
        if (!await CanManageAsync(offeringId)) return Forbid();
        var offering = await Db.CourseOfferings.Include(o => o.Course).Include(o => o.Assignments).ThenInclude(a => a.Submissions)
            .FirstOrDefaultAsync(o => o.Id == offeringId);
        return offering == null ? NotFound() : View(offering);
    }

    [HttpPost, Authorize(Roles = StaffOrAdmin)]
    public async Task<IActionResult> Create(int offeringId, string title, string? description, DateTime deadline, decimal maxMark, IFormFile? file)
    {
        if (!await CanManageAsync(offeringId)) return Forbid();
        if (string.IsNullOrWhiteSpace(title) || maxMark <= 0)
        { FlashError("Enter a title and a maximum mark above 0."); return RedirectToAction(nameof(List), new { offeringId }); }

        string? stored = null;
        if (file != null && file.Length > 0)
        {
            var (name, error) = await _files.SaveAsync(file);
            if (error != null) { FlashError(error); return RedirectToAction(nameof(List), new { offeringId }); }
            stored = name;
        }

        var assignment = new Assignment { OfferingId = offeringId, Title = title.Trim(), Description = description, Deadline = deadline, MaxMark = maxMark, FilePath = stored };
        Db.Assignments.Add(assignment);

        var userIds = await Db.Enrollments.Where(e => e.OfferingId == offeringId && e.Status == EnrollmentStatus.Active).Select(e => e.Student!.UserId).ToListAsync();
        foreach (var uid in userIds) Notify(uid, $"New assignment: {assignment.Title}.");
        await Db.SaveChangesAsync();
        Flash("Assignment created.");
        return RedirectToAction(nameof(List), new { offeringId });
    }

    [Authorize(Roles = StaffOrAdmin)]
    public async Task<IActionResult> Review(int id)
    {
        var assignment = await Db.Assignments.Include(a => a.Offering).ThenInclude(o => o!.Course)
            .Include(a => a.Submissions).ThenInclude(s => s.Student).ThenInclude(s => s!.User)
            .FirstOrDefaultAsync(a => a.Id == id);
        if (assignment == null) return NotFound();
        if (!await CanManageAsync(assignment.OfferingId)) return Forbid();
        return View(assignment);
    }

    [HttpPost, Authorize(Roles = StaffOrAdmin)]
    public async Task<IActionResult> Grade(int submissionId, decimal? mark, string? feedback, bool isPublished)
    {
        var submission = await Db.Submissions.Include(s => s.Assignment).Include(s => s.Student).FirstOrDefaultAsync(s => s.Id == submissionId);
        if (submission == null) return NotFound();
        if (!await CanManageAsync(submission.Assignment!.OfferingId)) return Forbid();
        if (mark != null && (mark < 0 || mark > submission.Assignment.MaxMark))
        { FlashError($"The mark must be between 0 and {submission.Assignment.MaxMark}."); return RedirectToAction(nameof(Review), new { id = submission.AssignmentId }); }

        var becamePublished = isPublished && !submission.IsPublished;
        submission.Mark = mark; submission.Feedback = feedback; submission.IsPublished = isPublished;
        if (becamePublished) Notify(submission.Student!.UserId, $"Your submission for {submission.Assignment.Title} was graded.");
        await Db.SaveChangesAsync();
        Flash("Saved.");
        return RedirectToAction(nameof(Review), new { id = submission.AssignmentId });
    }

    // Staff downloads a student's submission
    [Authorize(Roles = StaffOrAdmin)]
    public async Task<IActionResult> DownloadSubmission(int id)
    {
        var submission = await Db.Submissions.Include(s => s.Assignment).FirstOrDefaultAsync(s => s.Id == id);
        if (submission == null) return NotFound();
        if (!await CanManageAsync(submission.Assignment!.OfferingId)) return Forbid();
        var file = _files.Find(submission.FilePath);
        return file == null ? NotFound() : PhysicalFile(file.Value.Path, file.Value.ContentType, "submission" + Path.GetExtension(submission.FilePath));
    }

    // ================= STUDENT =================
    [Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> MyAssignments()
    {
        var student = await GetStudentAsync();
        if (student == null) return NotFound();

        var offeringIds = await Db.Enrollments.Where(e => e.StudentId == student.Id && e.Status == EnrollmentStatus.Active).Select(e => e.OfferingId).ToListAsync();
        ViewBag.Submissions = await Db.Submissions.Where(s => s.StudentId == student.Id).ToListAsync();
        var list = await Db.Assignments.Include(a => a.Offering).ThenInclude(o => o!.Course)
            .Where(a => offeringIds.Contains(a.OfferingId)).OrderBy(a => a.Deadline).ToListAsync();
        return View(list);
    }

    [HttpPost, Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> Submit(int assignmentId, IFormFile? file)
    {
        var student = await GetStudentAsync();
        var assignment = await Db.Assignments.FindAsync(assignmentId);
        if (student == null || assignment == null) return NotFound();

        // must be enrolled in the course
        if (!await Db.Enrollments.AnyAsync(e => e.StudentId == student.Id && e.OfferingId == assignment.OfferingId && e.Status == EnrollmentStatus.Active)) return Forbid();
        if (DateTime.Now > assignment.Deadline) { FlashError("The deadline has passed."); return RedirectToAction(nameof(MyAssignments)); }

        var (stored, error) = await _files.SaveAsync(file);
        if (error != null) { FlashError(error); return RedirectToAction(nameof(MyAssignments)); }

        var existing = await Db.Submissions.FirstOrDefaultAsync(s => s.AssignmentId == assignmentId && s.StudentId == student.Id);
        if (existing == null)
            Db.Submissions.Add(new Submission { AssignmentId = assignmentId, StudentId = student.Id, FilePath = stored! });
        else if (existing.IsPublished) { FlashError("This submission was already graded."); return RedirectToAction(nameof(MyAssignments)); }
        else { existing.FilePath = stored!; existing.SubmittedAt = DateTime.UtcNow; }   // re-upload before the deadline replaces the file
        await Db.SaveChangesAsync();
        Flash("Submission uploaded.");
        return RedirectToAction(nameof(MyAssignments));
    }

    // Assignment instructions file: only enrolled students and the course staff
    public async Task<IActionResult> DownloadAssignment(int id)
    {
        var assignment = await Db.Assignments.FindAsync(id);
        if (assignment == null) return NotFound();

        var allowed = false;
        if (User.IsInRole(Roles.Student))
        {
            var student = await GetStudentAsync();
            allowed = student != null && await Db.Enrollments.AnyAsync(e => e.StudentId == student.Id && e.OfferingId == assignment.OfferingId);
        }
        else allowed = await CanManageAsync(assignment.OfferingId);
        if (!allowed) return Forbid();

        var file = _files.Find(assignment.FilePath);
        return file == null ? NotFound() : PhysicalFile(file.Value.Path, file.Value.ContentType, "assignment" + Path.GetExtension(assignment.FilePath));
    }
}

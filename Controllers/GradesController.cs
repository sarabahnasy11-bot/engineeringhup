using EngineeringHub.Data;
using EngineeringHub.Models;
using EngineeringHub.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EngineeringHub.Controllers;

[Authorize]
public class GradesController : AppController
{
    private readonly GradingService _grading;
    public GradesController(AppDbContext db, GradingService grading) : base(db) { _grading = grading; }

    private const string StaffOrAdmin = "Admin,Doctor,TA";

    // Admin may work on any course; Doctors/TAs only on courses they are assigned to.
    private async Task<bool> CanAccessAsync(int offeringId) =>
        User.IsInRole(Roles.Admin) || await GetAssignmentAsync(offeringId) != null;

    private async Task<bool> CanGradeAsync(int offeringId)
    {
        if (User.IsInRole(Roles.Admin)) return true;
        var assignment = await GetAssignmentAsync(offeringId);
        return assignment != null && assignment.CanRecordGrades;
    }

    // ================= STAFF =================
    [Authorize(Roles = StaffOrAdmin)]
    public async Task<IActionResult> MyCourses()
    {
        var query = Db.CourseOfferings.Include(o => o.Course).Include(o => o.Semester).AsQueryable();
        if (!User.IsInRole(Roles.Admin))
        {
            var staff = await GetStaffAsync();
            if (staff == null) return NotFound();
            query = query.Where(o => o.Staff.Any(s => s.StaffId == staff.Id));
        }
        return View(await query.OrderByDescending(o => o.SemesterId).ThenBy(o => o.Course!.Code).ToListAsync());
    }

    [Authorize(Roles = StaffOrAdmin)]
    public async Task<IActionResult> Offering(int id)
    {
        if (!await CanAccessAsync(id)) return Forbid();
        var offering = await Db.CourseOfferings.Include(o => o.Course).Include(o => o.Semester)
            .Include(o => o.Assessments).Include(o => o.Enrollments)
            .FirstOrDefaultAsync(o => o.Id == id);
        if (offering == null) return NotFound();
        ViewBag.CanGrade = await CanGradeAsync(id);
        return View(offering);
    }

    [HttpPost, Authorize(Roles = StaffOrAdmin)]
    public async Task<IActionResult> AddAssessment(int offeringId, string name, string assessmentType, decimal maxMark, decimal weight, DateOnly? assessmentDate)
    {
        if (!await CanGradeAsync(offeringId)) return Forbid();
        if (string.IsNullOrWhiteSpace(name) || maxMark <= 0 || weight <= 0 || weight > 100)
        { FlashError("Enter a name, a maximum mark above 0 and a weight between 0 and 100."); return RedirectToAction(nameof(Offering), new { id = offeringId }); }

        var currentWeight = await Db.Assessments.Where(a => a.OfferingId == offeringId).SumAsync(a => (decimal?)a.Weight) ?? 0;
        if (currentWeight + weight > 100)
        { FlashError($"Weights would add up to {currentWeight + weight}. The total for one course cannot be more than 100."); return RedirectToAction(nameof(Offering), new { id = offeringId }); }

        Db.Assessments.Add(new Assessment { OfferingId = offeringId, Name = name.Trim(), AssessmentType = string.IsNullOrWhiteSpace(assessmentType) ? "Quiz" : assessmentType.Trim(), MaxMark = maxMark, Weight = weight, AssessmentDate = assessmentDate });
        await Db.SaveChangesAsync();
        Flash("Assessment added.");
        return RedirectToAction(nameof(Offering), new { id = offeringId });
    }

    [HttpPost, Authorize(Roles = StaffOrAdmin)]
    public async Task<IActionResult> DeleteAssessment(int id)
    {
        var assessment = await Db.Assessments.FindAsync(id);
        if (assessment == null) return NotFound();
        if (!await CanGradeAsync(assessment.OfferingId)) return Forbid();
        if (assessment.Status != AssessmentStatus.Draft || await Db.Grades.AnyAsync(g => g.AssessmentId == id))
        { FlashError("Only empty draft assessments can be deleted."); }
        else { Db.Assessments.Remove(assessment); await Db.SaveChangesAsync(); Flash("Assessment deleted."); }
        return RedirectToAction(nameof(Offering), new { id = assessment.OfferingId });
    }

    [HttpGet, Authorize(Roles = StaffOrAdmin)]
    public async Task<IActionResult> Enter(int id)
    {
        var assessment = await Db.Assessments.Include(a => a.Offering).ThenInclude(o => o!.Course)
            .FirstOrDefaultAsync(a => a.Id == id);
        if (assessment == null) return NotFound();
        if (!await CanAccessAsync(assessment.OfferingId)) return Forbid();

        ViewBag.CanGrade = await CanGradeAsync(assessment.OfferingId);
        ViewBag.Students = await Db.Enrollments.Include(e => e.Student).ThenInclude(s => s!.User)
            .Where(e => e.OfferingId == assessment.OfferingId && e.Status == EnrollmentStatus.Active)
            .OrderBy(e => e.Student!.StudentNumber).ToListAsync();
        ViewBag.Marks = await Db.Grades.Where(g => g.AssessmentId == id).ToDictionaryAsync(g => g.EnrollmentId, g => g.Mark);
        return View(assessment);
    }

    [HttpPost, Authorize(Roles = StaffOrAdmin)]
    public async Task<IActionResult> Enter(int id, Dictionary<int, decimal?> marks, string? reason)
    {
        var assessment = await Db.Assessments.FindAsync(id);
        if (assessment == null) return NotFound();
        if (!await CanGradeAsync(assessment.OfferingId)) return Forbid();
        if (assessment.Status != AssessmentStatus.Draft)
        { FlashError("Marks can only be changed while the assessment is a draft."); return RedirectToAction(nameof(Enter), new { id }); }

        var validIds = await Db.Enrollments.Where(e => e.OfferingId == assessment.OfferingId && e.Status == EnrollmentStatus.Active).Select(e => e.Id).ToListAsync();
        var existing = await Db.Grades.Where(g => g.AssessmentId == id).ToListAsync();

        foreach (var (enrollmentId, mark) in marks)
        {
            if (!validIds.Contains(enrollmentId) || mark == null) continue;   // ignore blank or foreign rows
            if (mark < 0 || mark > assessment.MaxMark)
            { FlashError($"Marks must be between 0 and {assessment.MaxMark}."); return RedirectToAction(nameof(Enter), new { id }); }

            var grade = existing.FirstOrDefault(g => g.EnrollmentId == enrollmentId);
            if (grade == null)
                Db.Grades.Add(new Grade { AssessmentId = id, EnrollmentId = enrollmentId, Mark = mark.Value, EnteredByUserId = UserId });
            else if (grade.Mark != mark.Value)
            {
                // every change is recorded
                Db.GradeChangeHistories.Add(new GradeChangeHistory { GradeId = grade.Id, OldMark = grade.Mark, NewMark = mark.Value, ChangedByUserId = UserId, Reason = reason });
                grade.Mark = mark.Value;
                grade.EnteredByUserId = UserId;
            }
        }
        await Db.SaveChangesAsync();
        Flash("Marks saved.");
        return RedirectToAction(nameof(Enter), new { id });
    }

    [HttpPost, Authorize(Roles = StaffOrAdmin)]
    public async Task<IActionResult> Submit(int id)
    {
        var assessment = await Db.Assessments.FindAsync(id);
        if (assessment == null) return NotFound();
        if (!await CanGradeAsync(assessment.OfferingId)) return Forbid();
        if (assessment.Status == AssessmentStatus.Draft)
        {
            assessment.Status = AssessmentStatus.Submitted;
            await Db.SaveChangesAsync();
            Flash("Submitted for approval. Students cannot see the marks until the administration publishes them.");
        }
        return RedirectToAction(nameof(Offering), new { id = assessment.OfferingId });
    }

    // ================= ADMIN: approve / publish =================
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Approvals()
    {
        var list = await Db.Assessments.Include(a => a.Offering).ThenInclude(o => o!.Course)
            .Where(a => a.Status == AssessmentStatus.Submitted || a.Status == AssessmentStatus.Published)
            .OrderBy(a => a.Status).ThenBy(a => a.Offering!.Course!.Code).ToListAsync();
        return View(list);
    }

    [HttpPost, Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Publish(int id)
    {
        var assessment = await Db.Assessments.Include(a => a.Offering).ThenInclude(o => o!.Course).FirstOrDefaultAsync(a => a.Id == id);
        if (assessment == null) return NotFound();
        if (assessment.Status != AssessmentStatus.Submitted) { FlashError("Only submitted assessments can be published."); return RedirectToAction(nameof(Approvals)); }

        assessment.Status = AssessmentStatus.Published;
        await Db.SaveChangesAsync();
        await _grading.RecalculateOfferingAsync(assessment.OfferingId);

        var userIds = await Db.Enrollments.Where(e => e.OfferingId == assessment.OfferingId && e.Status == EnrollmentStatus.Active)
            .Select(e => e.Student!.UserId).ToListAsync();
        foreach (var uid in userIds)
            Notify(uid, $"New grades published: {assessment.Name} in {assessment.Offering!.Course!.Code}.");
        await Db.SaveChangesAsync();
        Flash("Approved and published.");
        return RedirectToAction(nameof(Approvals));
    }

    [HttpPost, Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Return(int id)
    {
        var assessment = await Db.Assessments.FindAsync(id);
        if (assessment == null) return NotFound();
        var wasPublished = assessment.Status == AssessmentStatus.Published;
        assessment.Status = AssessmentStatus.Draft;
        await Db.SaveChangesAsync();
        if (wasPublished) await _grading.RecalculateOfferingAsync(assessment.OfferingId);
        Flash("Sent back to the doctor as a draft.");
        return RedirectToAction(nameof(Approvals));
    }

    // ================= STUDENT =================
    [Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> MyGrades()
    {
        var student = await GetStudentAsync();
        if (student == null) return NotFound();

        var enrollments = await Db.Enrollments
            .Include(e => e.Offering).ThenInclude(o => o!.Course)
            .Include(e => e.Offering).ThenInclude(o => o!.Semester)
            .Include(e => e.Offering).ThenInclude(o => o!.Assessments)
            .Include(e => e.Grades)
            .Where(e => e.StudentId == student.Id && e.Status == EnrollmentStatus.Active)   // only MY records
            .OrderByDescending(e => e.Offering!.SemesterId).ToListAsync();
        return View(enrollments);
    }

    [Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> Transcript()
    {
        var student = await GetStudentAsync();
        if (student == null) return NotFound();

        var enrollments = await Db.Enrollments
            .Include(e => e.Offering).ThenInclude(o => o!.Course)
            .Include(e => e.Offering).ThenInclude(o => o!.Semester).ThenInclude(s => s!.AcademicYear)
            .Where(e => e.StudentId == student.Id && e.LetterGrade != null)
            .OrderBy(e => e.Offering!.Semester!.StartDate).ToListAsync();

        ViewBag.Student = student;
        ViewBag.Cgpa = GradingService.CalculateGpa(enrollments);
        return View(enrollments);
    }
}

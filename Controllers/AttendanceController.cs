using EngineeringHub.Data;
using EngineeringHub.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace EngineeringHub.Controllers;

[Authorize]
public class AttendanceController : AppController
{
    public AttendanceController(AppDbContext db) : base(db) { }
    private const string StaffOrAdmin = "Admin,Doctor,TA";

    private async Task<bool> CanRecordAsync(int offeringId)
    {
        if (User.IsInRole(Roles.Admin)) return true;
        var a = await GetAssignmentAsync(offeringId);
        return a != null && a.CanRecordAttendance;
    }

    // ================= STAFF =================
    [Authorize(Roles = StaffOrAdmin)]
    public async Task<IActionResult> StaffIndex()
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
    public async Task<IActionResult> Sessions(int offeringId)
    {
        if (!await CanRecordAsync(offeringId)) return Forbid();
        var offering = await Db.CourseOfferings.Include(o => o.Course).Include(o => o.Sections).FirstOrDefaultAsync(o => o.Id == offeringId);
        if (offering == null) return NotFound();

        ViewBag.Sessions = await Db.AttendanceSessions.Include(s => s.Section).Include(s => s.Lab).Include(s => s.Records)
            .Where(s => s.OfferingId == offeringId).OrderByDescending(s => s.SessionDate).ToListAsync();
        ViewBag.Sections = new SelectList(offering.Sections, "Id", "Name");
        ViewBag.Labs = new SelectList(await Db.Labs.OrderBy(l => l.Name).ToListAsync(), "Id", "Name");
        return View(offering);
    }

    [HttpPost, Authorize(Roles = StaffOrAdmin)]
    public async Task<IActionResult> CreateSession(int offeringId, SessionType type, int? sectionId, int? labId, DateTime sessionDate)
    {
        if (!await CanRecordAsync(offeringId)) return Forbid();
        var staff = await GetStaffAsync();
        var session = new AttendanceSession
        {
            OfferingId = offeringId, SessionType = type, SessionDate = sessionDate,
            SectionId = sectionId, LabId = type == SessionType.Lab ? labId : null, CreatedByStaffId = staff?.Id
        };
        Db.AttendanceSessions.Add(session);
        await Db.SaveChangesAsync();
        return RedirectToAction(nameof(Mark), new { id = session.Id });
    }

    [HttpGet, Authorize(Roles = StaffOrAdmin)]
    public async Task<IActionResult> Mark(int id)
    {
        var session = await Db.AttendanceSessions.Include(s => s.Offering).ThenInclude(o => o!.Course)
            .Include(s => s.Section).Include(s => s.Lab).FirstOrDefaultAsync(s => s.Id == id);
        if (session == null) return NotFound();
        if (!await CanRecordAsync(session.OfferingId)) return Forbid();

        ViewBag.Students = await Db.Enrollments.Include(e => e.Student).ThenInclude(s => s!.User)
            .Where(e => e.OfferingId == session.OfferingId && e.Status == EnrollmentStatus.Active)
            .OrderBy(e => e.Student!.StudentNumber).ToListAsync();
        ViewBag.Existing = await Db.AttendanceRecords.Where(r => r.SessionId == id).ToDictionaryAsync(r => r.EnrollmentId, r => r.Status);
        return View(session);
    }

    [HttpPost, Authorize(Roles = StaffOrAdmin)]
    public async Task<IActionResult> Mark(int id, Dictionary<int, AttendanceStatus> statuses)
    {
        var session = await Db.AttendanceSessions.FindAsync(id);
        if (session == null) return NotFound();
        if (!await CanRecordAsync(session.OfferingId)) return Forbid();

        var valid = await Db.Enrollments.Where(e => e.OfferingId == session.OfferingId && e.Status == EnrollmentStatus.Active).Select(e => e.Id).ToListAsync();
        var existing = await Db.AttendanceRecords.Where(r => r.SessionId == id).ToListAsync();
        foreach (var (enrollmentId, status) in statuses)
        {
            if (!valid.Contains(enrollmentId)) continue;
            var record = existing.FirstOrDefault(r => r.EnrollmentId == enrollmentId);
            if (record == null) Db.AttendanceRecords.Add(new AttendanceRecord { SessionId = id, EnrollmentId = enrollmentId, Status = status });
            else record.Status = status;
        }
        await Db.SaveChangesAsync();
        Flash("Attendance saved.");
        return RedirectToAction(nameof(Sessions), new { offeringId = session.OfferingId });
    }

    // ================= STUDENT =================
    [Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> MyAttendance()
    {
        var student = await GetStudentAsync();
        if (student == null) return NotFound();

        var enrollments = await Db.Enrollments.Include(e => e.Offering).ThenInclude(o => o!.Course)
            .Where(e => e.StudentId == student.Id && e.Status == EnrollmentStatus.Active).ToListAsync();
        var ids = enrollments.Select(e => e.Id).ToList();
        ViewBag.Records = await Db.AttendanceRecords.Include(r => r.Session)
            .Where(r => ids.Contains(r.EnrollmentId))     // only MY records
            .OrderByDescending(r => r.Session!.SessionDate).ToListAsync();
        return View(enrollments);
    }
}

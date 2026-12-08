using EngineeringHub.Data;
using EngineeringHub.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace EngineeringHub.Controllers;

[Authorize(Roles = Roles.Admin)]
public class OfferingsController : AppController
{
    public OfferingsController(AppDbContext db) : base(db) { }

    public async Task<IActionResult> Index(int? semesterId)
    {
        var semesters = await Db.Semesters.Include(s => s.AcademicYear).OrderByDescending(s => s.StartDate).ToListAsync();
        semesterId ??= semesters.FirstOrDefault(s => s.IsCurrent)?.Id ?? semesters.FirstOrDefault()?.Id;
        ViewBag.Semesters = new SelectList(semesters.Select(s => new { s.Id, Name = s.AcademicYear!.Name + " - " + s.Name }), "Id", "Name", semesterId);
        ViewBag.SemesterId = semesterId;

        var offerings = await Db.CourseOfferings
            .Include(o => o.Course).Include(o => o.Semester).Include(o => o.Enrollments)
            .Include(o => o.Staff).ThenInclude(s => s.Staff).ThenInclude(s => s!.User)
            .Where(o => o.SemesterId == semesterId)
            .OrderBy(o => o.Course!.Code).ToListAsync();
        return View(offerings);
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? semesterId)
    {
        await LoadLists();
        return View(new CourseOffering { SemesterId = semesterId ?? 0 });
    }

    [HttpPost]
    public async Task<IActionResult> Create(CourseOffering model)
    {
        foreach (var key in new[] { "Course", "Semester", "Staff", "Sections", "Enrollments", "Assessments", "Assignments" }) ModelState.Remove(key);
        if (!ModelState.IsValid) { await LoadLists(); return View(model); }

        if (await Db.CourseOfferings.AnyAsync(o => o.CourseId == model.CourseId && o.SemesterId == model.SemesterId))
        {
            ModelState.AddModelError("", "This course is already offered in that semester.");
            await LoadLists();
            return View(model);
        }
        Db.CourseOfferings.Add(model);
        await Db.SaveChangesAsync();
        Flash("Offering created. Now assign a doctor and add sections.");
        return RedirectToAction(nameof(Details), new { id = model.Id });
    }

    private async Task LoadLists()
    {
        ViewBag.Courses = new SelectList(await Db.Courses.Where(c => c.IsActive).OrderBy(c => c.Code).Select(c => new { c.Id, Name = c.Code + " - " + c.Name }).ToListAsync(), "Id", "Name");
        var semesters = await Db.Semesters.Include(s => s.AcademicYear).OrderByDescending(s => s.StartDate).ToListAsync();
        ViewBag.SemesterList = new SelectList(semesters.Select(s => new { s.Id, Name = s.AcademicYear!.Name + " - " + s.Name }), "Id", "Name");
    }

    public async Task<IActionResult> Details(int id)
    {
        var offering = await Db.CourseOfferings
            .Include(o => o.Course).Include(o => o.Semester)
            .Include(o => o.Sections)
            .Include(o => o.Staff).ThenInclude(s => s.Staff).ThenInclude(s => s!.User)
            .Include(o => o.Enrollments)
            .FirstOrDefaultAsync(o => o.Id == id);
        if (offering == null) return NotFound();

        var assigned = offering.Staff.Select(s => s.StaffId).ToList();
        var staff = await Db.Staff.Include(s => s.User).Where(s => !assigned.Contains(s.Id)).ToListAsync();
        ViewBag.StaffList = new SelectList(staff.Select(s => new { s.Id, Name = s.User!.FullName + " (" + s.StaffType + ")" }), "Id", "Name");
        return View(offering);
    }

    [HttpPost]
    public async Task<IActionResult> Update(int id, int capacity, bool isRegistrationOpen)
    {
        var offering = await Db.CourseOfferings.FindAsync(id);
        if (offering == null) return NotFound();
        if (capacity < 1) { FlashError("Capacity must be at least 1."); return RedirectToAction(nameof(Details), new { id }); }
        offering.Capacity = capacity;
        offering.IsRegistrationOpen = isRegistrationOpen;
        await Db.SaveChangesAsync();
        Flash("Offering updated.");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var offering = await Db.CourseOfferings.Include(o => o.Staff).Include(o => o.Sections).FirstOrDefaultAsync(o => o.Id == id);
        if (offering == null) return NotFound();
        if (await Db.Enrollments.AnyAsync(e => e.OfferingId == id) || await Db.EnrollmentRequests.AnyAsync(r => r.OfferingId == id) || await Db.Assessments.AnyAsync(a => a.OfferingId == id))
        {
            FlashError("This offering already has students, requests or assessments. Close registration instead of deleting.");
            return RedirectToAction(nameof(Details), new { id });
        }
        Db.OfferingStaff.RemoveRange(offering.Staff);
        Db.Sections.RemoveRange(offering.Sections);
        Db.CourseOfferings.Remove(offering);
        await Db.SaveChangesAsync();
        Flash("Offering deleted.");
        return RedirectToAction(nameof(Index));
    }

    // ----- Staff assignment (doctors / TAs) -----
    [HttpPost]
    public async Task<IActionResult> AddStaff(int offeringId, int staffId)
    {
        if (!await Db.OfferingStaff.AnyAsync(o => o.OfferingId == offeringId && o.StaffId == staffId))
        {
            Db.OfferingStaff.Add(new OfferingStaff { OfferingId = offeringId, StaffId = staffId });
            await Db.SaveChangesAsync();
            Flash("Staff member assigned.");
        }
        return RedirectToAction(nameof(Details), new { id = offeringId });
    }

    [HttpPost]
    public async Task<IActionResult> SetPermissions(int id, bool canRecordGrades, bool canRecordAttendance)
    {
        var os = await Db.OfferingStaff.FindAsync(id);
        if (os == null) return NotFound();
        os.CanRecordGrades = canRecordGrades;
        os.CanRecordAttendance = canRecordAttendance;
        await Db.SaveChangesAsync();
        Flash("Permissions updated.");
        return RedirectToAction(nameof(Details), new { id = os.OfferingId });
    }

    [HttpPost]
    public async Task<IActionResult> RemoveStaff(int id)
    {
        var os = await Db.OfferingStaff.FindAsync(id);
        if (os == null) return NotFound();
        Db.OfferingStaff.Remove(os);
        await Db.SaveChangesAsync();
        Flash("Staff member removed from this course.");
        return RedirectToAction(nameof(Details), new { id = os.OfferingId });
    }

    // ----- Sections / practical groups -----
    [HttpPost]
    public async Task<IActionResult> AddSection(int offeringId, string name, SessionType type, int capacity)
    {
        if (string.IsNullOrWhiteSpace(name) || capacity < 1) FlashError("Give the section a name and a capacity of at least 1.");
        else
        {
            Db.Sections.Add(new Section { OfferingId = offeringId, Name = name.Trim(), Type = type, Capacity = capacity });
            await Db.SaveChangesAsync();
            Flash("Section added.");
        }
        return RedirectToAction(nameof(Details), new { id = offeringId });
    }

    [HttpPost]
    public async Task<IActionResult> DeleteSection(int id)
    {
        var section = await Db.Sections.FindAsync(id);
        if (section == null) return NotFound();
        if (await Db.EnrollmentSections.AnyAsync(e => e.SectionId == id) || await Db.AttendanceSessions.AnyAsync(a => a.SectionId == id))
            FlashError("Students or attendance sessions are linked to this section.");
        else { Db.Sections.Remove(section); await Db.SaveChangesAsync(); Flash("Section deleted."); }
        return RedirectToAction(nameof(Details), new { id = section.OfferingId });
    }
}

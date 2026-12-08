using EngineeringHub.Data;
using EngineeringHub.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EngineeringHub.Controllers;

[Authorize(Roles = Roles.Admin)]
public class SemestersController : AppController
{
    public SemestersController(AppDbContext db) : base(db) { }

    public async Task<IActionResult> Index() =>
        View(await Db.AcademicYears.Include(y => y.Semesters).OrderByDescending(y => y.Name).ToListAsync());

    [HttpPost]
    public async Task<IActionResult> AddYear(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) FlashError("Academic year name is required (example 2027/2028).");
        else { Db.AcademicYears.Add(new AcademicYear { Name = name.Trim() }); await Db.SaveChangesAsync(); Flash("Academic year added."); }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> AddSemester(int yearId, string name, DateOnly startDate, DateOnly endDate)
    {
        if (string.IsNullOrWhiteSpace(name) || endDate <= startDate)
        {
            FlashError("Give the semester a name and an end date after the start date.");
            return RedirectToAction(nameof(Index));
        }
        Db.Semesters.Add(new Semester { AcademicYearId = yearId, Name = name.Trim(), StartDate = startDate, EndDate = endDate });
        await Db.SaveChangesAsync();
        Flash("Semester added.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> SetCurrent(int semesterId)
    {
        var semester = await Db.Semesters.FindAsync(semesterId);
        if (semester == null) return NotFound();
        foreach (var s in await Db.Semesters.Where(s => s.IsCurrent).ToListAsync()) s.IsCurrent = false;
        foreach (var y in await Db.AcademicYears.Where(y => y.IsCurrent).ToListAsync()) y.IsCurrent = false;
        semester.IsCurrent = true;
        var year = await Db.AcademicYears.FindAsync(semester.AcademicYearId);
        if (year != null) year.IsCurrent = true;
        await Db.SaveChangesAsync();
        Flash("Current semester updated.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> DeleteSemester(int semesterId)
    {
        var semester = await Db.Semesters.FindAsync(semesterId);
        if (semester == null) return NotFound();
        if (await Db.CourseOfferings.AnyAsync(o => o.SemesterId == semesterId) || await Db.FeeStructures.AnyAsync(f => f.SemesterId == semesterId))
            FlashError("This semester already has offerings or fees.");
        else { Db.Semesters.Remove(semester); await Db.SaveChangesAsync(); Flash("Semester deleted."); }
        return RedirectToAction(nameof(Index));
    }
}

using EngineeringHub.Data;
using EngineeringHub.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace EngineeringHub.Controllers;

[Authorize(Roles = Roles.Admin)]
public class ProgramsController : AppController
{
    public ProgramsController(AppDbContext db) : base(db) { }

    public async Task<IActionResult> Index() =>
        View(await Db.AcademicPrograms.Include(p => p.Department).Include(p => p.Levels)
            .OrderBy(p => p.Department!.Name).ThenBy(p => p.Name).ToListAsync());

    private async Task LoadDepartments() =>
        ViewBag.Departments = new SelectList(await Db.Departments.OrderBy(d => d.Name).ToListAsync(), "Id", "Name");

    [HttpGet]
    public async Task<IActionResult> Edit(int? id)
    {
        await LoadDepartments();
        if (id == null) return View(new AcademicProgram());
        var program = await Db.AcademicPrograms.FindAsync(id);
        return program == null ? NotFound() : View(program);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(AcademicProgram model)
    {
        foreach (var key in new[] { "Department", "Levels", "Students", "ProgramCourses" }) ModelState.Remove(key);
        if (!ModelState.IsValid) { await LoadDepartments(); return View(model); }

        if (await Db.AcademicPrograms.AnyAsync(p => p.Code == model.Code && p.Id != model.Id))
        {
            ModelState.AddModelError(nameof(model.Code), "This code is already used by another program.");
            await LoadDepartments();
            return View(model);
        }

        if (model.Id == 0)
        {
            Db.AcademicPrograms.Add(model);
            await Db.SaveChangesAsync();
            // One level per year of study; the admin can rename / add / remove them later.
            for (var i = 1; i <= model.DurationYears; i++)
                Db.AcademicLevels.Add(new AcademicLevel { ProgramId = model.Id, LevelNumber = i, Name = $"Level {i}" });
        }
        else
        {
            var program = await Db.AcademicPrograms.FindAsync(model.Id);
            if (program == null) return NotFound();
            program.DepartmentId = model.DepartmentId; program.Name = model.Name; program.Code = model.Code;
            program.DegreeType = model.DegreeType; program.DurationYears = model.DurationYears; program.Description = model.Description;
        }
        await Db.SaveChangesAsync();
        Flash("Program saved.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var program = await Db.AcademicPrograms.Include(p => p.Levels).FirstOrDefaultAsync(p => p.Id == id);
        if (program == null) return NotFound();
        if (await Db.Students.AnyAsync(s => s.ProgramId == id) || await Db.ProgramCourses.AnyAsync(p => p.ProgramId == id))
        {
            FlashError("This program still has students or course plan entries.");
            return RedirectToAction(nameof(Index));
        }
        Db.AcademicLevels.RemoveRange(program.Levels);
        Db.AcademicPrograms.Remove(program);
        await Db.SaveChangesAsync();
        Flash("Program deleted.");
        return RedirectToAction(nameof(Index));
    }

    // ----- Levels of one program -----
    public async Task<IActionResult> Levels(int id)
    {
        var program = await Db.AcademicPrograms.Include(p => p.Levels).FirstOrDefaultAsync(p => p.Id == id);
        return program == null ? NotFound() : View(program);
    }

    [HttpPost]
    public async Task<IActionResult> AddLevel(int programId, string name)
    {
        if (string.IsNullOrWhiteSpace(name)) { FlashError("Level name is required."); return RedirectToAction(nameof(Levels), new { id = programId }); }
        var next = (await Db.AcademicLevels.Where(l => l.ProgramId == programId).MaxAsync(l => (int?)l.LevelNumber) ?? 0) + 1;
        Db.AcademicLevels.Add(new AcademicLevel { ProgramId = programId, LevelNumber = next, Name = name.Trim() });
        await Db.SaveChangesAsync();
        Flash("Level added.");
        return RedirectToAction(nameof(Levels), new { id = programId });
    }

    [HttpPost]
    public async Task<IActionResult> RenameLevel(int levelId, string name)
    {
        var level = await Db.AcademicLevels.FindAsync(levelId);
        if (level == null) return NotFound();
        if (!string.IsNullOrWhiteSpace(name)) { level.Name = name.Trim(); await Db.SaveChangesAsync(); Flash("Level renamed."); }
        return RedirectToAction(nameof(Levels), new { id = level.ProgramId });
    }

    [HttpPost]
    public async Task<IActionResult> DeleteLevel(int levelId)
    {
        var level = await Db.AcademicLevels.FindAsync(levelId);
        if (level == null) return NotFound();
        if (await Db.Students.AnyAsync(s => s.CurrentLevelId == levelId) || await Db.ProgramCourses.AnyAsync(p => p.AcademicLevelId == levelId))
            FlashError("This level is used by students or the course plan.");
        else { Db.AcademicLevels.Remove(level); await Db.SaveChangesAsync(); Flash("Level deleted."); }
        return RedirectToAction(nameof(Levels), new { id = level.ProgramId });
    }
}

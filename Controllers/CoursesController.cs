using EngineeringHub.Data;
using EngineeringHub.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace EngineeringHub.Controllers;

[Authorize(Roles = Roles.Admin)]
public class CoursesController : AppController
{
    public CoursesController(AppDbContext db) : base(db) { }

    public async Task<IActionResult> Index(string? q)
    {
        var query = Db.Courses.AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(c => c.Code.Contains(q) || c.Name.Contains(q));
        ViewBag.Q = q;
        return View(await query.OrderBy(c => c.Code).ToListAsync());
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return View(new Course());
        var course = await Db.Courses.FindAsync(id);
        return course == null ? NotFound() : View(course);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(Course model)
    {
        foreach (var key in new[] { "ProgramCourses", "Prerequisites", "Offerings" }) ModelState.Remove(key);
        if (!ModelState.IsValid) return View(model);

        if (await Db.Courses.AnyAsync(c => c.Code == model.Code && c.Id != model.Id))
        {
            ModelState.AddModelError(nameof(model.Code), "This course code already exists.");
            return View(model);
        }

        if (model.Id == 0) Db.Courses.Add(model);
        else
        {
            var course = await Db.Courses.FindAsync(model.Id);
            if (course == null) return NotFound();
            course.Code = model.Code; course.Name = model.Name; course.Description = model.Description;
            course.CreditHours = model.CreditHours; course.IsActive = model.IsActive;
        }
        await Db.SaveChangesAsync();
        Flash("Course saved.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var course = await Db.Courses.FindAsync(id);
        if (course == null) return NotFound();
        if (await Db.CourseOfferings.AnyAsync(o => o.CourseId == id) ||
            await Db.ProgramCourses.AnyAsync(p => p.CourseId == id) ||
            await Db.CoursePrerequisites.AnyAsync(p => p.CourseId == id || p.PrerequisiteCourseId == id))
        {
            FlashError("This course is used by offerings, a program plan or a prerequisite. Untick Active to hide it instead.");
            return RedirectToAction(nameof(Index));
        }
        Db.Courses.Remove(course);
        await Db.SaveChangesAsync();
        Flash("Course deleted.");
        return RedirectToAction(nameof(Index));
    }

    // ----- One course: prerequisites + which programs use it -----
    public async Task<IActionResult> Details(int id)
    {
        var course = await Db.Courses
            .Include(c => c.Prerequisites).ThenInclude(p => p.PrerequisiteCourse)
            .Include(c => c.ProgramCourses).ThenInclude(p => p.Program)
            .Include(c => c.ProgramCourses).ThenInclude(p => p.AcademicLevel)
            .FirstOrDefaultAsync(c => c.Id == id);
        if (course == null) return NotFound();

        ViewBag.OtherCourses = new SelectList(await Db.Courses.Where(c => c.Id != id).OrderBy(c => c.Code).ToListAsync(), "Id", "Code");
        var levels = await Db.AcademicLevels.Include(l => l.Program).OrderBy(l => l.Program!.Code).ThenBy(l => l.LevelNumber).ToListAsync();
        ViewBag.Levels = levels.Select(l => new SelectListItem { Value = l.Id.ToString(), Text = $"{l.Program!.Code} - {l.Name}" }).ToList();
        return View(course);
    }

    [HttpPost]
    public async Task<IActionResult> AddPrerequisite(int courseId, int prerequisiteId)
    {
        if (courseId == prerequisiteId) FlashError("A course cannot be its own prerequisite.");
        else if (await Db.CoursePrerequisites.AnyAsync(p => p.CourseId == courseId && p.PrerequisiteCourseId == prerequisiteId))
            FlashError("That prerequisite is already added.");
        else
        {
            Db.CoursePrerequisites.Add(new CoursePrerequisite { CourseId = courseId, PrerequisiteCourseId = prerequisiteId });
            await Db.SaveChangesAsync();
            Flash("Prerequisite added.");
        }
        return RedirectToAction(nameof(Details), new { id = courseId });
    }

    [HttpPost]
    public async Task<IActionResult> RemovePrerequisite(int id)
    {
        var p = await Db.CoursePrerequisites.FindAsync(id);
        if (p == null) return NotFound();
        Db.CoursePrerequisites.Remove(p);
        await Db.SaveChangesAsync();
        Flash("Prerequisite removed.");
        return RedirectToAction(nameof(Details), new { id = p.CourseId });
    }

    [HttpPost]
    public async Task<IActionResult> AddToProgram(int courseId, int levelId, int termNumber, bool isRequired)
    {
        var level = await Db.AcademicLevels.FindAsync(levelId);
        if (level == null) return NotFound();
        if (await Db.ProgramCourses.AnyAsync(p => p.ProgramId == level.ProgramId && p.CourseId == courseId))
            FlashError("This course is already in that program's plan.");
        else
        {
            Db.ProgramCourses.Add(new ProgramCourse
            {
                ProgramId = level.ProgramId, CourseId = courseId, AcademicLevelId = levelId,
                TermNumber = termNumber < 1 ? 1 : termNumber, IsRequired = isRequired
            });
            await Db.SaveChangesAsync();
            Flash("Course added to the program plan.");
        }
        return RedirectToAction(nameof(Details), new { id = courseId });
    }

    [HttpPost]
    public async Task<IActionResult> RemoveFromProgram(int id)
    {
        var pc = await Db.ProgramCourses.FindAsync(id);
        if (pc == null) return NotFound();
        Db.ProgramCourses.Remove(pc);
        await Db.SaveChangesAsync();
        Flash("Removed from the program plan.");
        return RedirectToAction(nameof(Details), new { id = pc.CourseId });
    }
}

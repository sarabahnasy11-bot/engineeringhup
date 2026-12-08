using EngineeringHub.Data;
using EngineeringHub.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EngineeringHub.Controllers;

[Authorize(Roles = Roles.Admin)]
public class DepartmentsController : AppController
{
    public DepartmentsController(AppDbContext db) : base(db) { }

    public async Task<IActionResult> Index() =>
        View(await Db.Departments.Include(d => d.Programs).OrderBy(d => d.Name).ToListAsync());

    [HttpGet]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return View(new Department());
        var dept = await Db.Departments.FindAsync(id);
        return dept == null ? NotFound() : View(dept);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(Department model)
    {
        ModelState.Remove(nameof(Department.Programs));
        if (!ModelState.IsValid) return View(model);

        if (await Db.Departments.AnyAsync(d => d.Code == model.Code && d.Id != model.Id))
        {
            ModelState.AddModelError(nameof(model.Code), "This code is already used by another department.");
            return View(model);
        }

        if (model.Id == 0) Db.Departments.Add(model);
        else
        {
            var dept = await Db.Departments.FindAsync(model.Id);
            if (dept == null) return NotFound();
            dept.Code = model.Code; dept.Name = model.Name;
            dept.Description = model.Description; dept.IsActive = model.IsActive;
        }
        await Db.SaveChangesAsync();
        Flash("Department saved.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var dept = await Db.Departments.Include(d => d.Programs).FirstOrDefaultAsync(d => d.Id == id);
        if (dept == null) return NotFound();
        if (dept.Programs.Any() || await Db.Staff.AnyAsync(s => s.DepartmentId == id))
        {
            FlashError("This department still has programs or staff. Remove them first, or untick Active to hide it.");
            return RedirectToAction(nameof(Index));
        }
        Db.Departments.Remove(dept);
        await Db.SaveChangesAsync();
        Flash("Department deleted.");
        return RedirectToAction(nameof(Index));
    }
}

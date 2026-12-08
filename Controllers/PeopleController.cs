using EngineeringHub.Data;
using EngineeringHub.Models;
using EngineeringHub.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace EngineeringHub.Controllers;

[Authorize(Roles = Roles.Admin)]
public class PeopleController : AppController
{
    private readonly UserManager<ApplicationUser> _users;
    public PeopleController(AppDbContext db, UserManager<ApplicationUser> users) : base(db) { _users = users; }

    // ---------- Students ----------
    public async Task<IActionResult> Students(string? q)
    {
        var query = Db.Students.Include(s => s.User).Include(s => s.Program).Include(s => s.CurrentLevel).AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(s => s.StudentNumber.Contains(q) || s.User!.FullName.Contains(q) || s.User!.Email!.Contains(q));
        ViewBag.Q = q;
        return View(await query.OrderBy(s => s.StudentNumber).ToListAsync());
    }

    private async Task LoadLevels()
    {
        var levels = await Db.AcademicLevels.Include(l => l.Program).OrderBy(l => l.Program!.Code).ThenBy(l => l.LevelNumber).ToListAsync();
        ViewBag.Levels = levels.Select(l => new SelectListItem { Value = l.Id.ToString(), Text = $"{l.Program!.Name} - {l.Name}" }).ToList();
    }

    [HttpGet]
    public async Task<IActionResult> CreateStudent() { await LoadLevels(); return View(new CreatePersonViewModel()); }

    [HttpPost]
    public async Task<IActionResult> CreateStudent(CreatePersonViewModel model)
    {
        if (string.IsNullOrWhiteSpace(model.StudentNumber)) ModelState.AddModelError(nameof(model.StudentNumber), "Student number is required.");
        else if (await Db.Students.AnyAsync(s => s.StudentNumber == model.StudentNumber))
            ModelState.AddModelError(nameof(model.StudentNumber), "This student number already exists.");
        var level = await Db.AcademicLevels.FindAsync(model.LevelId);
        if (level == null) ModelState.AddModelError(nameof(model.LevelId), "Choose a program and level.");
        ModelState.Remove(nameof(model.EmployeeNumber)); ModelState.Remove(nameof(model.Title));
        if (!ModelState.IsValid) { await LoadLevels(); return View(model); }

        var user = new ApplicationUser { UserName = model.Email, Email = model.Email, FullName = model.FullName, EmailConfirmed = true };
        var result = await _users.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors) ModelState.AddModelError("", e.Description);
            await LoadLevels();
            return View(model);
        }
        await _users.AddToRoleAsync(user, Roles.Student);
        Db.Students.Add(new Student { UserId = user.Id, StudentNumber = model.StudentNumber!, ProgramId = level!.ProgramId, CurrentLevelId = level.Id });
        await Db.SaveChangesAsync();
        Flash("Student account created.");
        return RedirectToAction(nameof(Students));
    }

    [HttpGet]
    public async Task<IActionResult> EditStudent(int id)
    {
        var student = await Db.Students.Include(s => s.User).Include(s => s.Program).FirstOrDefaultAsync(s => s.Id == id);
        if (student == null) return NotFound();
        await LoadLevels();
        return View(student);
    }

    [HttpPost]
    public async Task<IActionResult> EditStudent(int id, int levelId, bool isActive)
    {
        var student = await Db.Students.Include(s => s.User).FirstOrDefaultAsync(s => s.Id == id);
        var level = await Db.AcademicLevels.FindAsync(levelId);
        if (student == null || level == null) return NotFound();
        student.CurrentLevelId = level.Id;
        student.ProgramId = level.ProgramId;
        student.User!.IsActive = isActive;
        await Db.SaveChangesAsync();
        Flash("Student updated.");
        return RedirectToAction(nameof(Students));
    }

    // ---------- Doctors and TAs ----------
    public async Task<IActionResult> StaffList() =>
        View(await Db.Staff.Include(s => s.User).Include(s => s.Department).OrderBy(s => s.EmployeeNumber).ToListAsync());

    private async Task LoadDepartments() =>
        ViewBag.Departments = new SelectList(await Db.Departments.Where(d => d.IsActive).OrderBy(d => d.Name).ToListAsync(), "Id", "Name");

    [HttpGet]
    public async Task<IActionResult> CreateStaff() { await LoadDepartments(); return View(new CreatePersonViewModel { StaffType = StaffType.Doctor }); }

    [HttpPost]
    public async Task<IActionResult> CreateStaff(CreatePersonViewModel model)
    {
        if (string.IsNullOrWhiteSpace(model.EmployeeNumber)) ModelState.AddModelError(nameof(model.EmployeeNumber), "Employee number is required.");
        else if (await Db.Staff.AnyAsync(s => s.EmployeeNumber == model.EmployeeNumber))
            ModelState.AddModelError(nameof(model.EmployeeNumber), "This employee number already exists.");
        ModelState.Remove(nameof(model.StudentNumber)); ModelState.Remove(nameof(model.LevelId));
        if (!ModelState.IsValid) { await LoadDepartments(); return View(model); }

        var user = new ApplicationUser { UserName = model.Email, Email = model.Email, FullName = model.FullName, EmailConfirmed = true };
        var result = await _users.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors) ModelState.AddModelError("", e.Description);
            await LoadDepartments();
            return View(model);
        }
        await _users.AddToRoleAsync(user, model.StaffType == StaffType.Doctor ? Roles.Doctor : Roles.TA);
        Db.Staff.Add(new Staff { UserId = user.Id, EmployeeNumber = model.EmployeeNumber!, DepartmentId = model.DepartmentId, StaffType = model.StaffType, Title = model.Title });
        await Db.SaveChangesAsync();
        Flash("Staff account created.");
        return RedirectToAction(nameof(StaffList));
    }
}

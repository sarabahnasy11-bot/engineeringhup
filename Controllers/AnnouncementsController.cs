using EngineeringHub.Data;
using EngineeringHub.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace EngineeringHub.Controllers;

[Authorize]
public class AnnouncementsController : AppController
{
    public AnnouncementsController(AppDbContext db) : base(db) { }

    public async Task<IActionResult> Index()
    {
        var query = Db.Announcements.Include(a => a.Department).AsQueryable();

        // faculty-wide announcements + the ones for the user's own department
        if (!User.IsInRole(Roles.Admin))
        {
            int? deptId = null;
            if (User.IsInRole(Roles.Student)) deptId = (await GetStudentAsync())?.Program?.DepartmentId;
            else deptId = (await GetStaffAsync())?.DepartmentId;
            query = query.Where(a => a.DepartmentId == null || a.DepartmentId == deptId);
        }
        return View(await query.OrderByDescending(a => a.CreatedAt).Take(50).ToListAsync());
    }

    [HttpGet, Authorize(Roles = "Admin,Doctor")]
    public async Task<IActionResult> Create()
    {
        ViewBag.Departments = new SelectList(await Db.Departments.OrderBy(d => d.Name).ToListAsync(), "Id", "Name");
        return View(new Announcement());
    }

    [HttpPost, Authorize(Roles = "Admin,Doctor")]
    public async Task<IActionResult> Create(Announcement model)
    {
        ModelState.Remove(nameof(Announcement.Department)); ModelState.Remove(nameof(Announcement.AuthorUserId));
        if (!ModelState.IsValid)
        {
            ViewBag.Departments = new SelectList(await Db.Departments.OrderBy(d => d.Name).ToListAsync(), "Id", "Name");
            return View(model);
        }

        // Doctors can only publish for their own department. Only admins publish faculty-wide.
        if (!User.IsInRole(Roles.Admin))
            model.DepartmentId = (await GetStaffAsync())?.DepartmentId;

        model.AuthorUserId = UserId;
        model.CreatedAt = DateTime.UtcNow;
        Db.Announcements.Add(model);

        // Notify the people who can see it
        var students = Db.Students.AsQueryable();
        var staff = Db.Staff.AsQueryable();
        if (model.DepartmentId != null)
        {
            students = students.Where(s => s.Program!.DepartmentId == model.DepartmentId);
            staff = staff.Where(s => s.DepartmentId == model.DepartmentId);
        }
        var userIds = (await students.Select(s => s.UserId).ToListAsync()).Concat(await staff.Select(s => s.UserId).ToListAsync());
        foreach (var uid in userIds.Where(u => u != UserId)) Notify(uid, "New announcement: " + model.Title);

        await Db.SaveChangesAsync();
        Flash("Announcement published.");
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Notifications() =>
        View(await Db.Notifications.Where(n => n.UserId == UserId).OrderByDescending(n => n.CreatedAt).Take(100).ToListAsync());

    [HttpPost]
    public async Task<IActionResult> MarkAllRead()
    {
        var unread = await Db.Notifications.Where(n => n.UserId == UserId && !n.IsRead).ToListAsync();
        foreach (var n in unread) n.IsRead = true;
        await Db.SaveChangesAsync();
        return RedirectToAction(nameof(Notifications));
    }
}

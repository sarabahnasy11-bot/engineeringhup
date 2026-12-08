using System.Security.Claims;
using EngineeringHub.Data;
using EngineeringHub.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EngineeringHub.Controllers;

// Base class for our controllers: shared helpers so we do not repeat code.
public abstract class AppController : Controller
{
    protected readonly AppDbContext Db;
    protected AppController(AppDbContext db) { Db = db; }

    protected string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";

    protected Task<Student?> GetStudentAsync() =>
        Db.Students.Include(s => s.Program).Include(s => s.CurrentLevel)
            .FirstOrDefaultAsync(s => s.UserId == UserId);

    protected Task<Staff?> GetStaffAsync() =>
        Db.Staff.FirstOrDefaultAsync(s => s.UserId == UserId);

    protected void Flash(string message) => TempData["Success"] = message;
    protected void FlashError(string message) => TempData["Error"] = message;

    // Adds a notification row. The caller must call SaveChanges afterwards.
    protected void Notify(string userId, string message) =>
        Db.Notifications.Add(new Notification { UserId = userId, Message = message });

    // Is the logged-in staff member assigned to this offering? (Admin always allowed.)
    protected async Task<OfferingStaff?> GetAssignmentAsync(int offeringId)
    {
        var staff = await GetStaffAsync();
        if (staff == null) return null;
        return await Db.OfferingStaff.FirstOrDefaultAsync(o => o.OfferingId == offeringId && o.StaffId == staff.Id);
    }
}

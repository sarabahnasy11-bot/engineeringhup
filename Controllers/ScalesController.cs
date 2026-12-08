using EngineeringHub.Data;
using EngineeringHub.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EngineeringHub.Controllers;

// The administrator configures grading rules here. Nothing is hard-coded.
[Authorize(Roles = Roles.Admin)]
public class ScalesController : AppController
{
    public ScalesController(AppDbContext db) : base(db) { }

    public async Task<IActionResult> Index() =>
        View(await Db.GradingScales.Include(s => s.Points).OrderByDescending(s => s.IsActive).ToListAsync());

    [HttpPost]
    public async Task<IActionResult> AddScale(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) FlashError("Scale name is required.");
        else { Db.GradingScales.Add(new GradingScale { Name = name.Trim() }); await Db.SaveChangesAsync(); Flash("Scale added. Add its letter grades below."); }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Activate(int id)
    {
        foreach (var s in await Db.GradingScales.ToListAsync()) s.IsActive = s.Id == id;
        await Db.SaveChangesAsync();
        Flash("Active scale changed. Existing final grades update the next time grades are published or returned.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> AddPoint(int scaleId, string letterGrade, decimal minPercent, decimal points, bool isPassing)
    {
        if (string.IsNullOrWhiteSpace(letterGrade) || minPercent < 0 || minPercent > 100 || points < 0)
            FlashError("Enter a letter, a minimum percentage between 0 and 100 and non-negative points.");
        else
        {
            Db.GradePoints.Add(new GradePoint { GradingScaleId = scaleId, LetterGrade = letterGrade.Trim(), MinPercent = minPercent, Points = points, IsPassing = isPassing });
            await Db.SaveChangesAsync();
            Flash("Grade row added.");
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> DeletePoint(int id)
    {
        var point = await Db.GradePoints.FindAsync(id);
        if (point == null) return NotFound();
        Db.GradePoints.Remove(point);
        await Db.SaveChangesAsync();
        Flash("Grade row deleted.");
        return RedirectToAction(nameof(Index));
    }
}

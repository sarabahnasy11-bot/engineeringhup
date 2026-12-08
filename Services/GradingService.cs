using EngineeringHub.Data;
using EngineeringHub.Models;
using Microsoft.EntityFrameworkCore;

namespace EngineeringHub.Services;

// Calculates course totals, letter grades and GPA using the ACTIVE grading scale
// that the administrator configured. No university rules are hard-coded here.
public class GradingService
{
    private readonly AppDbContext _db;
    public GradingService(AppDbContext db) => _db = db;

    // Recalculates the final mark of every active student in one offering.
    // Only PUBLISHED assessments are counted. A letter grade is given only when the
    // published assessments add up to a full 100 weight (the course is fully graded).
    public async Task RecalculateOfferingAsync(int offeringId)
    {
        var scale = await _db.GradingScales.Include(s => s.Points)
            .FirstOrDefaultAsync(s => s.IsActive);

        var assessments = await _db.Assessments
            .Where(a => a.OfferingId == offeringId && a.Status == AssessmentStatus.Published)
            .ToListAsync();

        var enrollments = await _db.Enrollments
            .Include(e => e.Grades)
            .Where(e => e.OfferingId == offeringId && e.Status == EnrollmentStatus.Active)
            .ToListAsync();

        var fullyGraded = assessments.Sum(a => a.Weight) >= 100;

        foreach (var enrollment in enrollments)
        {
            decimal total = 0;
            foreach (var assessment in assessments)
            {
                var grade = enrollment.Grades.FirstOrDefault(g => g.AssessmentId == assessment.Id);
                if (grade != null && assessment.MaxMark > 0)
                    total += grade.Mark / assessment.MaxMark * assessment.Weight;
            }

            enrollment.FinalMark = Math.Round(total, 2);
            enrollment.LetterGrade = null;
            enrollment.GradePoints = null;
            enrollment.IsPassed = null;

            if (fullyGraded && scale != null)
            {
                var point = scale.Points
                    .OrderByDescending(p => p.MinPercent)
                    .FirstOrDefault(p => enrollment.FinalMark >= p.MinPercent);
                if (point != null)
                {
                    enrollment.LetterGrade = point.LetterGrade;
                    enrollment.GradePoints = point.Points;
                    enrollment.IsPassed = point.IsPassing;
                }
            }
        }

        await _db.SaveChangesAsync();
    }

    // GPA = sum(points x credit hours) / sum(credit hours). The enrollments passed in
    // must include Offering and Offering.Course.
    public static decimal? CalculateGpa(IEnumerable<Enrollment> enrollments)
    {
        var graded = enrollments
            .Where(e => e.GradePoints != null && e.Offering?.Course != null)
            .ToList();
        var credits = graded.Sum(e => e.Offering!.Course!.CreditHours);
        if (credits == 0) return null;
        var weighted = graded.Sum(e => e.GradePoints!.Value * e.Offering!.Course!.CreditHours);
        return Math.Round(weighted / credits, 2);
    }
}

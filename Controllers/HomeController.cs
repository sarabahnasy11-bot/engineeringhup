using EngineeringHub.Data;
using EngineeringHub.Models;
using EngineeringHub.Services;
using EngineeringHub.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EngineeringHub.Controllers;

public class HomeController : AppController
{
    public HomeController(AppDbContext db) : base(db) { }

    [AllowAnonymous]
    public IActionResult Index() => View();

    [Authorize]
    public async Task<IActionResult> Dashboard()
    {
        var vm = new DashboardViewModel();

        if (User.IsInRole(Roles.Admin))
        {
            vm.Departments = await Db.Departments.CountAsync();
            vm.Programs = await Db.AcademicPrograms.CountAsync();
            vm.Students = await Db.Students.CountAsync();
            vm.StaffCount = await Db.Staff.CountAsync();
            vm.Courses = await Db.Courses.CountAsync();
            vm.PendingRequests = await Db.EnrollmentRequests.CountAsync(r => r.Status == RequestStatus.Pending);
            vm.PendingGradeApprovals = await Db.Assessments.CountAsync(a => a.Status == AssessmentStatus.Submitted);
            vm.TotalCollected = await Db.Payments.Where(p => p.Status == PaymentStatus.Succeeded)
                .SumAsync(p => (decimal?)p.Amount) ?? 0;
        }
        else if (User.IsInRole(Roles.Student))
        {
            var student = await GetStudentAsync();
            if (student != null)
            {
                vm.ProgramName = student.Program?.Name;
                vm.LevelName = student.CurrentLevel?.Name;
                var enrollments = await Db.Enrollments
                    .Include(e => e.Offering).ThenInclude(o => o!.Course)
                    .Where(e => e.StudentId == student.Id).ToListAsync();
                vm.ActiveCourses = enrollments.Count(e => e.Status == EnrollmentStatus.Active);
                vm.Gpa = GradingService.CalculateGpa(enrollments);

                var invoices = await Db.StudentInvoices.Where(i => i.StudentId == student.Id && i.Status != InvoiceStatus.Cancelled).ToListAsync();
                var invoiceIds = invoices.Select(i => i.Id).ToList();
                var paid = await Db.Payments.Where(p => invoiceIds.Contains(p.InvoiceId) && p.Status == PaymentStatus.Succeeded)
                    .SumAsync(p => (decimal?)p.Amount) ?? 0;
                vm.Balance = invoices.Sum(i => i.TotalAmount) - paid;
            }
        }
        else
        {
            var staff = await GetStaffAsync();
            if (staff != null)
            {
                vm.TeachingOfferings = await Db.CourseOfferings
                    .Include(o => o.Course).Include(o => o.Semester)
                    .Where(o => o.Staff.Any(s => s.StaffId == staff.Id))
                    .ToListAsync();
            }
        }

        vm.Announcements = await Db.Announcements.OrderByDescending(a => a.CreatedAt).Take(5).ToListAsync();
        return View(vm);
    }

    [AllowAnonymous]
    public IActionResult Error() => View();
}

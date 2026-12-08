using EngineeringHub.Data;
using EngineeringHub.Models;
using EngineeringHub.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace EngineeringHub.Controllers;

[Authorize]
public class FinanceController : AppController
{
    private readonly IPaymentGateway _gateway;
    public FinanceController(AppDbContext db, IPaymentGateway gateway) : base(db) { _gateway = gateway; }

    // ================= ADMIN =================
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Admin()
    {
        ViewBag.Fees = await Db.FeeStructures.Include(f => f.Program).Include(f => f.Semester).OrderByDescending(f => f.Id).ToListAsync();
        ViewBag.Programs = new SelectList(await Db.AcademicPrograms.OrderBy(p => p.Name).ToListAsync(), "Id", "Name");
        var semesters = await Db.Semesters.Include(s => s.AcademicYear).OrderByDescending(s => s.StartDate).ToListAsync();
        ViewBag.Semesters = new SelectList(semesters.Select(s => new { s.Id, Name = s.AcademicYear!.Name + " - " + s.Name }), "Id", "Name");
        ViewBag.Collected = await Db.Payments.Where(p => p.Status == PaymentStatus.Succeeded).SumAsync(p => (decimal?)p.Amount) ?? 0;
        ViewBag.Outstanding = (await Db.StudentInvoices.Where(i => i.Status != InvoiceStatus.Cancelled).SumAsync(i => (decimal?)i.TotalAmount) ?? 0) - (decimal)ViewBag.Collected;
        ViewBag.PendingInstallments = await Db.InvoiceInstallments
            .Include(i => i.Invoice).ThenInclude(i => i!.Student).ThenInclude(s => s!.User)
            .Where(i => i.Status == InstallmentStatus.Pending && i.Invoice!.Status != InvoiceStatus.Cancelled)
            .OrderBy(i => i.DueDate).Take(200).ToListAsync();
        var invoices = await Db.StudentInvoices.Include(i => i.Student).ThenInclude(s => s!.User)
            .Include(i => i.FeeStructure).Include(i => i.Payments)
            .OrderByDescending(i => i.Id).Take(100).ToListAsync();
        return View(invoices);
    }

    [HttpPost, Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> AddFee(int programId, int semesterId, string name, decimal amount)
    {
        if (string.IsNullOrWhiteSpace(name) || amount <= 0) FlashError("Enter a name and an amount above 0.");
        else
        {
            Db.FeeStructures.Add(new FeeStructure { ProgramId = programId, SemesterId = semesterId, Name = name.Trim(), Amount = amount });
            await Db.SaveChangesAsync();
            Flash("Fee structure added.");
        }
        return RedirectToAction(nameof(Admin));
    }

    // Creates one invoice per student of the program, split into equal installments.
    [HttpPost, Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> GenerateInvoices(int feeId, int installments, DateOnly firstDueDate, int daysBetween)
    {
        var fee = await Db.FeeStructures.FindAsync(feeId);
        if (fee == null) return NotFound();
        if (installments < 1 || installments > 12 || daysBetween < 1)
        { FlashError("Use 1 to 12 installments and at least 1 day between them."); return RedirectToAction(nameof(Admin)); }

        var students = await Db.Students.Where(s => s.ProgramId == fee.ProgramId && s.User!.IsActive).ToListAsync();
        var created = 0;
        foreach (var student in students)
        {
            if (await Db.StudentInvoices.AnyAsync(i => i.StudentId == student.Id && i.FeeStructureId == fee.Id)) continue;   // no duplicates

            var invoice = new StudentInvoice
            {
                StudentId = student.Id, FeeStructureId = fee.Id, TotalAmount = fee.Amount, DueDate = firstDueDate,
                InvoiceNumber = $"INV-{fee.Id}-{student.Id}-{DateTime.UtcNow:yyMMdd}"
            };
            var each = Math.Round(fee.Amount / installments, 2);
            for (var n = 1; n <= installments; n++)
            {
                // the last installment takes the rounding difference
                var amount = n == installments ? fee.Amount - each * (installments - 1) : each;
                invoice.Installments.Add(new InvoiceInstallment { Number = n, Amount = amount, DueDate = firstDueDate.AddDays(daysBetween * (n - 1)) });
            }
            Db.StudentInvoices.Add(invoice);
            Notify(student.UserId, $"A new invoice was issued: {fee.Name}.");
            created++;
        }
        await Db.SaveChangesAsync();
        Flash($"{created} invoice(s) created.");
        return RedirectToAction(nameof(Admin));
    }

    // Admin records a cash payment received at the cashier
    [HttpPost, Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> RecordCash(int installmentId)
    {
        var error = await ProcessPaymentAsync(installmentId, PaymentMethod.Cash, studentId: null);
        if (error != null) FlashError(error); else Flash("Cash payment recorded.");
        return RedirectToAction(nameof(Admin));
    }

    // ================= STUDENT =================
    [Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> MyAccount()
    {
        var student = await GetStudentAsync();
        if (student == null) return NotFound();

        var invoices = await Db.StudentInvoices
            .Include(i => i.FeeStructure).Include(i => i.Installments).Include(i => i.Payments)
            .Where(i => i.StudentId == student.Id && i.Status != InvoiceStatus.Cancelled)   // only MY invoices
            .OrderBy(i => i.DueDate).ToListAsync();

        ViewBag.Total = invoices.Sum(i => i.TotalAmount);
        ViewBag.Paid = invoices.SelectMany(i => i.Payments).Where(p => p.Status == PaymentStatus.Succeeded).Sum(p => p.Amount);
        return View(invoices);
    }

    [Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> History()
    {
        var student = await GetStudentAsync();
        if (student == null) return NotFound();
        var payments = await Db.Payments.Include(p => p.Invoice).ThenInclude(i => i!.FeeStructure)
            .Where(p => p.Invoice!.StudentId == student.Id)
            .OrderByDescending(p => p.CreatedAt).ToListAsync();
        return View(payments);
    }

    [HttpPost, Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> Pay(int installmentId, PaymentMethod method)
    {
        if (method == PaymentMethod.Cash)
        { FlashError("Cash is paid at the faculty cashier. Choose card or wallet to pay online."); return RedirectToAction(nameof(MyAccount)); }

        var student = await GetStudentAsync();
        if (student == null) return NotFound();
        var error = await ProcessPaymentAsync(installmentId, method, student.Id);
        if (error != null) FlashError(error); else Flash("Payment successful. You can download your receipt from Payment history.");
        return RedirectToAction(nameof(MyAccount));
    }

    // The ONE place where payments are processed. Rules:
    //  - the amount comes from the database, never from the browser
    //  - the installment must belong to the logged-in student (when a student pays)
    //  - an already-paid installment is rejected (no duplicate payment)
    //  - balances are updated only after the gateway confirms success on the server
    private async Task<string?> ProcessPaymentAsync(int installmentId, PaymentMethod method, int? studentId)
    {
        var installment = await Db.InvoiceInstallments.Include(i => i.Invoice).ThenInclude(i => i!.Installments)
            .Include(i => i.Invoice).ThenInclude(i => i!.Student)
            .FirstOrDefaultAsync(i => i.Id == installmentId);
        if (installment == null) return "Installment not found.";
        if (studentId != null && installment.Invoice!.StudentId != studentId) return "Installment not found.";
        if (installment.Status == InstallmentStatus.Paid) return "This installment is already paid.";
        if (installment.Invoice!.Status == InvoiceStatus.Cancelled) return "This invoice was cancelled.";

        // Online payments must go in order: earlier installments first
        var earlierUnpaid = installment.Invoice.Installments.Any(i => i.Number < installment.Number && i.Status != InstallmentStatus.Paid);
        if (earlierUnpaid) return "Please pay the earlier installments first.";

        var payment = new Payment { InvoiceId = installment.InvoiceId, InstallmentId = installment.Id, Amount = installment.Amount, Method = method, Status = PaymentStatus.Pending };
        Db.Payments.Add(payment);
        await Db.SaveChangesAsync();

        var result = await _gateway.ChargeAsync(installment.Amount, method, $"inst-{installment.Id}");

        Db.PaymentTransactions.Add(new PaymentTransaction
        {
            PaymentId = payment.Id, ProviderReference = method == PaymentMethod.Cash ? "CASH-" + Guid.NewGuid().ToString("N")[..12].ToUpper() : result.Reference,
            Status = result.Success ? PaymentStatus.Succeeded : PaymentStatus.Failed
        });

        if (!result.Success)
        {
            payment.Status = PaymentStatus.Failed;
            await Db.SaveChangesAsync();
            return "The payment was not completed. Nothing was charged.";
        }

        payment.Status = PaymentStatus.Succeeded;
        payment.PaidAt = DateTime.UtcNow;
        payment.ReceiptNumber = $"RCT-{DateTime.UtcNow:yyMMdd}-{payment.Id:D6}";
        installment.Status = InstallmentStatus.Paid;
        installment.Invoice.Status = installment.Invoice.Installments.All(i => i.Status == InstallmentStatus.Paid)
            ? InvoiceStatus.Paid : InvoiceStatus.PartiallyPaid;
        Notify(installment.Invoice.Student!.UserId, $"Payment received: {installment.Amount:N2} (receipt {payment.ReceiptNumber}).");

        try { await Db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException)
        {
            // two payments for the same installment at the same moment: RowVersion stops the second one
            return "This installment was just updated by another request. Please check your account.";
        }
        return null;
    }

    // Printable receipt. A student can only open their own; admin can open any.
    public async Task<IActionResult> Receipt(int id)
    {
        var payment = await Db.Payments.Include(p => p.Invoice).ThenInclude(i => i!.Student).ThenInclude(s => s!.User)
            .Include(p => p.Invoice).ThenInclude(i => i!.FeeStructure)
            .FirstOrDefaultAsync(p => p.Id == id && p.Status == PaymentStatus.Succeeded);
        if (payment == null) return NotFound();

        if (!User.IsInRole(Roles.Admin))
        {
            var student = await GetStudentAsync();
            if (student == null || payment.Invoice!.StudentId != student.Id) return NotFound();
        }
        return View(payment);
    }
}

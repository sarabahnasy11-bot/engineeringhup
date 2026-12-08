using System.ComponentModel.DataAnnotations;

namespace EngineeringHub.Models;

public class FeeStructure
{
    public int Id { get; set; }
    public int ProgramId { get; set; }
    public AcademicProgram? Program { get; set; }
    public int SemesterId { get; set; }
    public Semester? Semester { get; set; }
    [Required, MaxLength(150)] public string Name { get; set; } = "";
    public decimal Amount { get; set; }
}

public class StudentInvoice
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public Student? Student { get; set; }
    public int FeeStructureId { get; set; }
    public FeeStructure? FeeStructure { get; set; }
    [Required, MaxLength(30)] public string InvoiceNumber { get; set; } = "";
    public decimal TotalAmount { get; set; }
    public DateOnly DueDate { get; set; }
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Unpaid;
    [Timestamp] public byte[]? RowVersion { get; set; }

    public List<InvoiceInstallment> Installments { get; set; } = new();
    public List<Payment> Payments { get; set; } = new();
}

public class InvoiceInstallment
{
    public int Id { get; set; }
    public int InvoiceId { get; set; }
    public StudentInvoice? Invoice { get; set; }
    public int Number { get; set; }
    public decimal Amount { get; set; }
    public DateOnly DueDate { get; set; }
    public InstallmentStatus Status { get; set; } = InstallmentStatus.Pending;
    [Timestamp] public byte[]? RowVersion { get; set; }
}

public class Payment
{
    public int Id { get; set; }
    public int InvoiceId { get; set; }
    public StudentInvoice? Invoice { get; set; }
    public int? InstallmentId { get; set; }
    public InvoiceInstallment? Installment { get; set; }
    public decimal Amount { get; set; }
    public PaymentMethod Method { get; set; }
    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? PaidAt { get; set; }
    [MaxLength(40)] public string? ReceiptNumber { get; set; }
    public List<PaymentTransaction> Transactions { get; set; } = new();
}

public class PaymentTransaction
{
    public int Id { get; set; }
    public int PaymentId { get; set; }
    public Payment? Payment { get; set; }
    [MaxLength(50)] public string Provider { get; set; } = "Simulation";
    [Required, MaxLength(100)] public string ProviderReference { get; set; } = "";
    public PaymentStatus Status { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

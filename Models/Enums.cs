namespace EngineeringHub.Models;

public enum StaffType { Doctor = 1, TA = 2 }
public enum RequestStatus { Pending = 1, Approved = 2, Rejected = 3, Cancelled = 4 }
public enum EnrollmentStatus { Active = 1, Withdrawn = 2 }
public enum AssessmentStatus { Draft = 1, Submitted = 2, Approved = 3, Published = 4 }
public enum SessionType { Lecture = 1, Section = 2, Lab = 3 }
public enum AttendanceStatus { Present = 1, Absent = 2, Excused = 3 }
public enum InvoiceStatus { Unpaid = 1, PartiallyPaid = 2, Paid = 3, Cancelled = 4 }
public enum InstallmentStatus { Pending = 1, Paid = 2 }
public enum PaymentMethod { Cash = 1, Card = 2, Wallet = 3 }
public enum PaymentStatus { Pending = 1, Succeeded = 2, Failed = 3 }
public enum ProjectStatus { Proposed = 1, InProgress = 2, Completed = 3 }

public static class Roles
{
    public const string Admin = "Admin";
    public const string Student = "Student";
    public const string Doctor = "Doctor";
    public const string TA = "TA";
    public const string Staff = "Doctor,TA";
    public static readonly string[] All = { Admin, Student, Doctor, TA };
}

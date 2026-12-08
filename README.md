# Engineering Hub - Engineering Faculty Management System

ASP.NET Core MVC (.NET 10) + Entity Framework Core (Code First) + SQL Server + ASP.NET Core Identity + Bootstrap.

## How to run (Visual Studio 2026)
1. Unzip the folder. In Visual Studio: **File > Open > Project/Solution** and pick `EngineeringHub.slnx`
   (or `EngineeringHub.csproj`). "Open Folder" also works.
2. Wait for NuGet restore (needs internet).
3. Check `appsettings.json` > `DefaultConnection`. The default uses SQL Server LocalDB: `(localdb)\MSSQLLocalDB`.
   If you use a full SQL Server, change `Server=` to its name.
4. **Create the first migration** (once): **Tools > NuGet Package Manager > Package Manager Console**, then run:

       Add-Migration InitialCreate

   (The database itself is created automatically when the app starts. `Update-Database` is optional.)
5. Press **F5**. On first start the app creates the database, roles, and sample data.

## Development accounts (CHANGE THEM before any real use)
| Role    | Email                          | Password       |
|---------|--------------------------------|----------------|
| Admin   | admin@engineeringhub.local     | Admin@12345    |
| Doctor  | doctor@engineeringhub.local    | Doctor@12345   |
| TA      | ta@engineeringhub.local        | Ta@123456      |
| Student | student@engineeringhub.local   | Student@12345  |

## Important notes
* The grading scale (A/B/C/D/F with 90/80/70/60) is a **placeholder**, not your faculty's rules.
  Edit it from **Admin > Grading scale**.
* No tuition amounts are included. Admin creates fee structures and generates invoices.
* Payments are **simulated**. `Services/PaymentGateway.cs` holds the interface to replace with a real provider later.
* Uploaded files are stored in `App_Data/uploads` (not public) and served only through permission-checked actions.

## Already implemented
Login/roles, 4 dashboards, departments, programs + configurable levels, years/semesters, courses (prerequisites,
program plan), offerings (staff permissions, sections), students/staff accounts, registration (request, approve/reject,
direct admin registration, prerequisite/capacity/duplicate checks), assessments, marks (with change history), submit,
approve/publish, GPA + transcript, grading scale admin, fee structures, invoices + installments, simulated payment,
receipts, attendance (sessions + marking + student view), assignments (upload/submit/grade), announcements, notifications.

## Tables exist in the database but have NO screens yet
Labs and Schedules screens, Engineering Projects (members, supervisors, evaluations, documents), Course materials,
Course questions/answers, assigning students to sections, profile settings, SignalR.

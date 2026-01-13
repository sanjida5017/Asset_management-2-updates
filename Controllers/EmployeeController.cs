using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using AssetManagement.Data;
using AssetManagement.DataModel;
using AssetManagement.Services;
using Microsoft.AspNetCore.SignalR;
using AssetManagement.Hubs;

namespace AssetManagement.Controllers
{
    [Authorize]
    public class EmployeeController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly NotificationService _notificationService;
        private readonly IHubContext<NotificationHub> _hubContext;

        public EmployeeController(ApplicationDbContext context, NotificationService notificationService, IHubContext<NotificationHub> hubContext)
        {
            _context = context;
            _notificationService = notificationService;
            _hubContext = hubContext;
        }

        // GET: Employee
        public async Task<IActionResult> Index()
        {
            var employees = _context.Employees.Include(e => e.Department).Where(e => e.IsActive);
            return View(await employees.ToListAsync());
        }

        // GET: Employee/Details/5
        public async Task<IActionResult> Details(Guid? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var employee = await _context.Employees
                .FirstOrDefaultAsync(m => m.EmployeeId == id.Value);
            if (employee == null)
            {
                return NotFound();
            }

            return View(employee);
        }

        // GET: Employee/Create
        public IActionResult Create()
        {
            ViewData["DepartmentId"] = new SelectList(_context.Departments, "DepartmentId", "DepartmentName");
            
            var employee = new Employee
            {
                EmployeeCode = GenerateEmployeeCode()
            };
            return View(employee);
        }

        private string GenerateEmployeeCode()
        {
            return $"EMP-{DateTime.Now:yyyyMMdd}-{Guid.NewGuid().ToString().Substring(0, 6).ToUpper()}";
        }

        // POST: Employee/Create
        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("EmployeeId,EmployeeCode,FullName,Email,Phone,NID,Address,Birthdate,Gender,Age,DepartmentId,JobTitle,IsActive")] Employee employee)
        {
            if (ModelState.IsValid)
            {
                // Ensure EmployeeCode is set
                if (string.IsNullOrEmpty(employee.EmployeeCode))
                {
                    employee.EmployeeCode = GenerateEmployeeCode();
                }

                // Check for duplicate EmployeeCode
                if (await _context.Employees.AnyAsync(e => e.EmployeeCode == employee.EmployeeCode))
                {
                    ModelState.AddModelError("EmployeeCode", "Employee ID must be unique. Please try again.");
                    ViewData["DepartmentId"] = new SelectList(_context.Departments, "DepartmentId", "DepartmentName", employee.DepartmentId);
                    return View(employee);
                }

                // Check for duplicate NID
                if (await _context.Employees.AnyAsync(e => e.NID == employee.NID))
                {
                    ModelState.AddModelError("NID", "NID already exists.");
                }

                // Check for duplicate Email
                if (await _context.Employees.AnyAsync(e => e.Email == employee.Email))
                {
                    ModelState.AddModelError("Email", "Email already exists.");
                }

                // Check for duplicate Phone
                if (await _context.Employees.AnyAsync(e => e.Phone == employee.Phone))
                {
                    ModelState.AddModelError("Phone", "Phone number already exists.");
                }

                 // Check Birthdate (redundant with Attribute but good for double safety)
                if (employee.Birthdate.Date > DateTime.Now.Date)
                {
                    ModelState.AddModelError("Birthdate", "Birthdate cannot be in the future.");
                }
                
                if (!ModelState.IsValid)
                {
                    ViewData["DepartmentId"] = new SelectList(_context.Departments, "DepartmentId", "DepartmentName", employee.DepartmentId);
                    return View(employee);
                }

                employee.EmployeeId = Guid.NewGuid();
                _context.Add(employee);
                await _context.SaveChangesAsync();
                await _notificationService.CreateNotification($"A new employee has been created: {employee.FullName}", "Create", "Employee");
                await _hubContext.Clients.All.SendAsync("ReceiveMessage", "System", $"A new employee has been created: {employee.FullName}");
                return RedirectToAction(nameof(Index));
            }
            ViewData["DepartmentId"] = new SelectList(_context.Departments, "DepartmentId", "DepartmentName", employee.DepartmentId);
            return View(employee);
        }

        // GET: Employee/Edit/5
        public async Task<IActionResult> Edit(Guid? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var employee = await _context.Employees.FindAsync(id);
            if (employee == null)
            {
                return NotFound();
            }
            ViewData["DepartmentId"] = new SelectList(_context.Departments, "DepartmentId", "DepartmentName", employee.DepartmentId);
            return View(employee);
        }

        // POST: Employee/Edit/5
        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(Guid id, [Bind("EmployeeId,EmployeeCode,FullName,Email,Phone,NID,Address,Birthdate,Gender,Age,DepartmentId,JobTitle,IsActive")] Employee employee)
        {
            if (id != employee.EmployeeId)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                 // Check for duplicate NID (excluding current employee)
                if (await _context.Employees.AnyAsync(e => e.NID == employee.NID && e.EmployeeId != id))
                {
                    ModelState.AddModelError("NID", "NID already exists.");
                }

                // Check for duplicate Email (excluding current employee)
                if (await _context.Employees.AnyAsync(e => e.Email == employee.Email && e.EmployeeId != id))
                {
                    ModelState.AddModelError("Email", "Email already exists.");
                }

                // Check for duplicate Phone (excluding current employee)
                if (await _context.Employees.AnyAsync(e => e.Phone == employee.Phone && e.EmployeeId != id))
                {
                    ModelState.AddModelError("Phone", "Phone number already exists.");
                }

                 // Check Birthdate
                if (employee.Birthdate.Date > DateTime.Now.Date)
                {
                    ModelState.AddModelError("Birthdate", "Birthdate cannot be in the future.");
                }

                if (!ModelState.IsValid)
                {
                    ViewData["DepartmentId"] = new SelectList(_context.Departments, "DepartmentId", "DepartmentName", employee.DepartmentId);
                    return View(employee);
                }

                try
                {
                    _context.Update(employee);
                    await _context.SaveChangesAsync();
                    await _notificationService.CreateNotification($"An employee has been updated: {employee.FullName}", "Update", "Employee");
                    await _hubContext.Clients.All.SendAsync("ReceiveMessage", "System", $"An employee has been updated: {employee.FullName}");
                    return RedirectToAction(nameof(Index));
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!EmployeeExists(employee.EmployeeId))
                    {
                        return NotFound();
                    }
                    else
                    {
                        throw;
                    }
                }
            }
            ViewData["DepartmentId"] = new SelectList(_context.Departments, "DepartmentId", "DepartmentName", employee.DepartmentId);
            return View(employee);
        }

        // GET: Employee/Delete/5
        public async Task<IActionResult> Delete(Guid? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var employee = await _context.Employees
                .FirstOrDefaultAsync(m => m.EmployeeId == id.Value);
            if (employee == null)
            {
                return NotFound();
            }

            return View(employee);
        }

        // POST: Employee/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(Guid id)
        {
            var employee = await _context.Employees.FindAsync(id);
            if (employee != null)
            {
                // Check if employee has any active distributed assets
                var hasActiveAssets = await _context.DistributedAssets
                    .AnyAsync(d => d.EmployeeId == id && d.EndDate == null);

                if (hasActiveAssets)
                {
                    ModelState.AddModelError(string.Empty, "Cannot delete employee with active asset assignments. Please return all assets first.");
                    return View("Delete", employee);
                }

                // Soft Delete
                employee.IsActive = false;
                _context.Update(employee);
                await _context.SaveChangesAsync();
                
                return RedirectToAction(nameof(Index));
            }
            return RedirectToAction(nameof(Index));
        }

        private bool EmployeeExists(Guid id)
        {
            return _context.Employees.Any(e => e.EmployeeId == id);
        }

        [AcceptVerbs("GET", "POST")]
        public IActionResult IsEmployeeIdUnique(Guid employeeId)
        {
            var isUnique = !_context.Employees.Any(e => e.EmployeeId == employeeId);
            return Json(isUnique);
        }

        [AcceptVerbs("GET", "POST")]
        public IActionResult IsEmailUnique(string email, Guid? employeeId)
        {
            if (employeeId.HasValue)
            {
                var isUnique = !_context.Employees.Any(e => e.Email == email && e.EmployeeId != employeeId.Value);
                return Json(isUnique);
            }
            else
            {
                var isUnique = !_context.Employees.Any(e => e.Email == email);
                return Json(isUnique);
            }
        }

        [AcceptVerbs("GET", "POST")]
        public IActionResult IsPhoneUnique(string phone, Guid? employeeId)
        {
            if (employeeId.HasValue)
            {
                var isUnique = !_context.Employees.Any(e => e.Phone == phone && e.EmployeeId != employeeId.Value);
                return Json(isUnique);
            }
            else
            {
                var isUnique = !_context.Employees.Any(e => e.Phone == phone);
                return Json(isUnique);
            }
        }

        [AcceptVerbs("GET", "POST")]
        public IActionResult IsNidUnique(string nid, Guid? employeeId)
        {
            if (employeeId.HasValue)
            {
                var isUnique = !_context.Employees.Any(e => e.NID == nid && e.EmployeeId != employeeId.Value);
                return Json(isUnique);
            }
            else
            {
                var isUnique = !_context.Employees.Any(e => e.NID == nid);
                return Json(isUnique);
            }
        }
    }
}

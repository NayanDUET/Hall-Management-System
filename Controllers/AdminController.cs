using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SHMS.Web.Constants;
using SHMS.Web.Data;
using SHMS.Web.Models;
using SHMS.Web.Models.Enums;
using SHMS.Web.Services;
using SHMS.Web.ViewModels;

namespace SHMS.Web.Controllers;

[Authorize(Roles = Roles.Admin)]
public class AdminController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IAllocationService _allocation;
    private readonly IPriorityService _priority;
    private readonly IRoomQueryService _roomQuery;

    public AdminController(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        IAllocationService allocation,
        IPriorityService priority,
        IRoomQueryService roomQuery)
    {
        _db = db;
        _userManager = userManager;
        _allocation = allocation;
        _priority = priority;
        _roomQuery = roomQuery;
    }



    [HttpGet]
    public async Task<IActionResult> Dashboard()
    {
        var pending = await _priority
            .RankQuery(_db.AllocationRequests
                .AsNoTracking()
                .Include(r => r.Room)
                    .ThenInclude(room => room!.Hall)
                .Include(r => r.StudentGroup)
                .Include(r => r.RequestedBy)
                .Include(r => r.Members)
                    .ThenInclude(m => m.Student)
                .Where(r => r.Status == RequestStatus.Pending))
            .ToListAsync();

        var availableBeds = await _roomQuery.GetAvailableBedsAsync();

        var rows = new List<PendingRequestViewModel>(pending.Count);
        var perRoomPosition = new Dictionary<int, int>();
        var globalPosition = 1;

        foreach (var request in pending)
        {
            perRoomPosition.TryGetValue(request.RoomId, out var roomRank);
            roomRank++;
            perRoomPosition[request.RoomId] = roomRank;

            rows.Add(new PendingRequestViewModel
            {
                Request = request,
                GlobalPosition = globalPosition++,
                RoomPosition = roomRank,
                RoomAvailableBeds = availableBeds.TryGetValue(request.RoomId, out var free) ? free : 0,
            
                HasStaleSnapshot = request.Members.Any(m =>
                    m.Student is not null
                    && m.Student.CGPA.HasValue
                    && m.Student.CGPA.Value != m.CgpaSnapshot)
            });
        }

        var roomStats = await _db.Rooms
            .AsNoTracking()
            .Where(r => r.IsActive)
            .Select(r => new { r.Capacity, Occupied = r.Allocations.Count(a => a.IsActive) })
            .ToListAsync();

        var complaintStats = await _db.Complaints
            .AsNoTracking()
            .Select(c => new { c.Status, c.Priority })
            .ToListAsync();

        var studentRoleUsers = await _userManager.GetUsersInRoleAsync(Roles.Student);

        var model = new AdminDashboardViewModel
        {
            Hall = await _db.Halls.AsNoTracking().FirstOrDefaultAsync(),
            PendingRequests = rows,
            RuleDescription = _priority.RuleDescription,
            TotalRooms = roomStats.Count,
            TotalBeds = roomStats.Sum(r => r.Capacity),
            OccupiedBeds = roomStats.Sum(r => r.Occupied),
            PendingRequestCount = pending.Count,
            StudentCount = studentRoleUsers.Count,
            HousedStudentCount = await _db.RoomAllocations.CountAsync(a => a.IsActive),
            OpenComplaintCount = complaintStats.Count(c =>
                c.Status is ComplaintStatus.Open or ComplaintStatus.InProgress),
            UrgentComplaintCount = complaintStats.Count(c =>
                c.Priority == ComplaintPriority.Urgent
                && c.Status is ComplaintStatus.Open or ComplaintStatus.InProgress),
            ActiveGroupCount = await _db.StudentGroups.CountAsync(g =>
                g.Status != GroupStatus.Disbanded && g.Status != GroupStatus.Allocated),
            RecentComplaints = await _db.Complaints
                .AsNoTracking()
                .Include(c => c.Student)
                .Include(c => c.Room)
                .Where(c => c.Status == ComplaintStatus.Open || c.Status == ComplaintStatus.InProgress)
                .OrderByDescending(c => c.SubmittedAt)
                .Take(5)
                .ToListAsync(),
            RecentDecisions = await _db.AllocationRequests
                .AsNoTracking()
                .Include(r => r.Room)
                .Include(r => r.Members)
                    .ThenInclude(m => m.Student)
                .Include(r => r.DecidedBy)
                .Where(r => r.Status == RequestStatus.Approved || r.Status == RequestStatus.Rejected)
                .OrderByDescending(r => r.DecisionAt)
                .Take(6)
                .ToListAsync()
        };

        return View(model);
    }



    [HttpGet]
    public async Task<IActionResult> RequestDetails(int id)
    {
        var request = await _db.AllocationRequests
            .AsNoTracking()
            .Include(r => r.Room)
                .ThenInclude(room => room!.Hall)
            .Include(r => r.Room)
                .ThenInclude(room => room!.Allocations)
                    .ThenInclude(a => a.Student)
            .Include(r => r.StudentGroup)
            .Include(r => r.RequestedBy)
            .Include(r => r.DecidedBy)
            .Include(r => r.Members)
                .ThenInclude(m => m.Student)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (request is null || request.Room is null)
        {
            return NotFound();
        }

        var room = request.Room;
        var freeBeds = room.AvailableBeds;

        var model = new RequestReviewViewModel
        {
            Request = request,
            Room = room,
            CurrentResidents = room.CurrentResidents.ToList(),
            RoomQueue = await _roomQuery.GetRankedApplicantsAsync(room.Id, null),
            RoomAvailableBeds = freeBeds
        };

        if (request.Status != RequestStatus.Pending)
        {
            model.CannotApproveReason =
                $"This request was already {request.Status.ToString().ToLowerInvariant()}.";
        }
        else if (!room.IsActive)
        {
            model.CannotApproveReason =
                $"Room {room.RoomNumber} is closed for allocation. Reopen it first.";
        }
        else if (freeBeds < request.BedsRequested)
        {
            model.CannotApproveReason =
                $"Only {freeBeds} bed(s) free but this request needs {request.BedsRequested}.";
        }
        else
        {
            var memberIds = request.Members.Select(m => m.StudentId).ToList();

            var housed = await _db.RoomAllocations
                .AsNoTracking()
                .Where(a => a.IsActive && memberIds.Contains(a.StudentId))
                .Select(a => a.Student!.FullName)
                .ToListAsync();

            if (housed.Count > 0)
            {
                model.CannotApproveReason =
                    "Already housed elsewhere: " + string.Join(", ", housed);
            }
            else
            {
                model.CanApprove = true;
            }
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id, string? decisionNote)
    {
        var adminId = _userManager.GetUserId(User);
        if (adminId is null)
        {
            return Challenge();
        }

        var result = await _allocation.ApproveAsync(id, adminId, Clean(decisionNote));

        if (result.Succeeded)
        {
            TempData["Success"] = result.SuccessMessage;
            return RedirectToAction(nameof(Dashboard));
        }

        TempData["Error"] = result.Error;
        return RedirectToAction(nameof(RequestDetails), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(int id, string? decisionNote)
    {
        var adminId = _userManager.GetUserId(User);
        if (adminId is null)
        {
            return Challenge();
        }

        var result = await _allocation.RejectAsync(id, adminId, Clean(decisionNote));

        if (result.Succeeded)
        {
            TempData["Success"] = result.SuccessMessage;
            return RedirectToAction(nameof(Dashboard));
        }

        TempData["Error"] = result.Error;
        return RedirectToAction(nameof(RequestDetails), new { id });
    }


    [HttpGet]
    public async Task<IActionResult> Students(string? search, string? department, string? housing)
    {
        var studentIds = (await _userManager.GetUsersInRoleAsync(Roles.Student))
            .Select(u => u.Id)
            .ToList();

        var query = _db.Users
            .AsNoTracking()
            .Where(u => studentIds.Contains(u.Id));

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(u => u.FullName.Contains(term)
                                  || (u.StudentId != null && u.StudentId.Contains(term))
                                  || (u.Email != null && u.Email.Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(department))
        {
            query = query.Where(u => u.Department == department);
        }

        var students = await query
            .OrderByDescending(u => u.CGPA)
            .ThenBy(u => u.FullName)
            .ToListAsync();

        var activeAllocations = await _db.RoomAllocations
            .AsNoTracking()
            .Include(a => a.Room)
                .ThenInclude(r => r!.Hall)
            .Where(a => a.IsActive && studentIds.Contains(a.StudentId))
            .ToListAsync();


        var allocationByStudent = activeAllocations
            .GroupBy(a => a.StudentId)
            .ToDictionary(g => g.Key, g => g.First());

        var pendingCounts = await _db.AllocationRequestMembers
            .AsNoTracking()
            .Where(m => m.AllocationRequest!.Status == RequestStatus.Pending)
            .GroupBy(m => m.StudentId)
            .Select(g => new { StudentId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.StudentId, x => x.Count);

        var rows = students.Select(s => new StudentRowViewModel
        {
            Student = s,
            CurrentAllocation = allocationByStudent.TryGetValue(s.Id, out var alloc) ? alloc : null,
            PendingRequestCount = pendingCounts.TryGetValue(s.Id, out var count) ? count : 0
        }).ToList();

        rows = housing switch
        {
            "housed" => rows.Where(r => r.IsHoused).ToList(),
            "unhoused" => rows.Where(r => !r.IsHoused).ToList(),
            _ => rows
        };

        return View(new StudentListViewModel
        {
            Students = rows,
            Search = search,
            DepartmentFilter = department,
            HousingFilter = housing,
            Departments = await _db.Users
                .AsNoTracking()
                .Where(u => studentIds.Contains(u.Id) && u.Department != null)
                .Select(u => u.Department!)
                .Distinct()
                .OrderBy(d => d)
                .ToListAsync(),
            TotalStudents = studentIds.Count,
            HousedCount = activeAllocations.Count
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleStudentActive(string id)
    {
        var student = await _db.Users.FirstOrDefaultAsync(u => u.Id == id);
        if (student is null)
        {
            return NotFound();
        }

        student.IsActive = !student.IsActive;
        await _db.SaveChangesAsync();

        TempData["Success"] = student.IsActive
            ? $"{student.FullName} reactivated."
            : $"{student.FullName} deactivated — they can no longer sign in.";

        return RedirectToAction(nameof(Students));
    }

    [HttpGet]
    public async Task<IActionResult> Allocations(int? floor, string? search, bool includeVacated = false)
    {
        var query = _db.RoomAllocations
            .AsNoTracking()
            .Include(a => a.Student)
            .Include(a => a.Room)
                .ThenInclude(r => r!.Hall)
            .AsQueryable();

        if (!includeVacated)
        {
            query = query.Where(a => a.IsActive);
        }

        if (floor.HasValue)
        {
            query = query.Where(a => a.Room!.Floor == floor.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(a => a.Student!.FullName.Contains(term)
                                  || (a.Student!.StudentId != null && a.Student.StudentId.Contains(term))
                                  || a.Room!.RoomNumber.Contains(term));
        }

        return View(new AllocationRegisterViewModel
        {
            Allocations = await query
                .OrderByDescending(a => a.IsActive)
                .ThenBy(a => a.Room!.Floor)
                .ThenBy(a => a.Room!.RoomNumber)
                .ThenBy(a => a.Student!.FullName)
                .ToListAsync(),
            FloorFilter = floor,
            Search = search,
            IncludeVacated = includeVacated,
            AvailableFloors = await _db.Rooms
                .AsNoTracking()
                .Select(r => r.Floor)
                .Distinct()
                .OrderBy(f => f)
                .ToListAsync()
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Vacate(int id, string? reason)
    {
        var adminId = _userManager.GetUserId(User);
        if (adminId is null)
        {
            return Challenge();
        }

        var result = await _allocation.VacateAsync(id, adminId, Clean(reason));

        if (result.Succeeded)
        {
            TempData["Success"] = result.SuccessMessage;
        }
        else
        {
            TempData["Error"] = result.Error;
        }

        return RedirectToAction(nameof(Allocations));
    }


    [HttpGet]
    public async Task<IActionResult> AssignManually(int? roomId)
    {
        var model = new ManualAssignViewModel { RoomId = roomId ?? 0 };
        await PopulateAssignOptionsAsync(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignManually(ManualAssignViewModel model)
    {
        var adminId = _userManager.GetUserId(User);
        if (adminId is null)
        {
            return Challenge();
        }

        if (!ModelState.IsValid)
        {
            await PopulateAssignOptionsAsync(model);
            return View(model);
        }

        var result = await _allocation.ManualAssignAsync(model.RoomId, model.StudentId, adminId);

        if (result.Succeeded)
        {
            TempData["Success"] = result.SuccessMessage;
            return RedirectToAction(nameof(Allocations));
        }

        ModelState.AddModelError(string.Empty, result.Error!);
        await PopulateAssignOptionsAsync(model);
        return View(model);
    }


    private static string? Clean(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private async Task PopulateAssignOptionsAsync(ManualAssignViewModel model)
    {
        var rooms = await _db.Rooms
            .AsNoTracking()
            .Include(r => r.Hall)
            .Include(r => r.Allocations)
            .Where(r => r.IsActive)
            .OrderBy(r => r.Floor)
            .ThenBy(r => r.RoomNumber)
            .ToListAsync();

        model.Rooms = rooms.Where(r => r.AvailableBeds > 0).ToList();

        var studentIds = (await _userManager.GetUsersInRoleAsync(Roles.Student))
            .Select(u => u.Id)
            .ToList();

        var housedIds = await _db.RoomAllocations
            .AsNoTracking()
            .Where(a => a.IsActive)
            .Select(a => a.StudentId)
            .ToListAsync();

        model.UnhousedStudents = await _db.Users
            .AsNoTracking()
            .Where(u => studentIds.Contains(u.Id)
                     && u.IsActive
                     && !housedIds.Contains(u.Id))
            .OrderByDescending(u => u.CGPA)
            .ThenBy(u => u.FullName)
            .ToListAsync();
    }
}

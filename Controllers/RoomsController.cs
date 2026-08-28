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


public class RoomsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IPriorityService _priority;
    private readonly IRoomQueryService _roomQuery;

    public RoomsController(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        IPriorityService priority,
        IRoomQueryService roomQuery)
    {
        _db = db;
        _userManager = userManager;
        _priority = priority;
        _roomQuery = roomQuery;
    }


    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Index(
        int? floor, RoomType? type, string? availability, string? search)
    {
        var query = _db.Rooms
            .AsNoTracking()
            .Include(r => r.Hall)
            .Include(r => r.Allocations)
                .ThenInclude(a => a.Student)
            .AsQueryable();

        if (floor.HasValue)
        {
            query = query.Where(r => r.Floor == floor.Value);
        }

        if (type.HasValue)
        {
            query = query.Where(r => r.RoomType == type.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(r => r.RoomNumber.Contains(term));
        }

        var rooms = await query
            .OrderBy(r => r.Floor)
            .ThenBy(r => r.RoomNumber)
            .ToListAsync();

        
        rooms = availability switch
        {
            "vacant" => rooms.Where(r => r.IsActive && r.IsEmpty).ToList(),
            "partial" => rooms.Where(r => r.IsActive && !r.IsEmpty && !r.IsFull).ToList(),
            "available" => rooms.Where(r => r.IsActive && r.AvailableBeds > 0).ToList(),
            "full" => rooms.Where(r => r.IsActive && r.IsFull).ToList(),
            _ => rooms
        };

        var model = new RoomDirectoryViewModel
        {
            Hall = await _db.Halls.AsNoTracking().FirstOrDefaultAsync(),
            Rooms = rooms,
            PendingCounts = await _roomQuery.GetPendingCountsAsync(),
            RuleDescription = _priority.RuleDescription,
            FloorFilter = floor,
            TypeFilter = type,
            AvailabilityFilter = availability,
            Search = search,
            AvailableFloors = await _db.Rooms
                .AsNoTracking()
                .Select(r => r.Floor)
                .Distinct()
                .OrderBy(f => f)
                .ToListAsync()
        };

        if (User.Identity?.IsAuthenticated == true && User.IsInRole(Roles.Student))
        {
            var userId = _userManager.GetUserId(User);

            if (userId is not null)
            {
                model.ViewerCanApply = !await _db.RoomAllocations
                    .AnyAsync(a => a.StudentId == userId && a.IsActive);

                model.ViewerPendingRoomIds = await _db.AllocationRequests
                    .Where(r => r.Status == RequestStatus.Pending
                             && r.Members.Any(m => m.StudentId == userId))
                    .Select(r => r.RoomId)
                    .Distinct()
                    .ToListAsync();
            }
        }

        return View(model);
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Details(int id)
    {
        var room = await _db.Rooms
            .AsNoTracking()
            .Include(r => r.Hall)
            .Include(r => r.Allocations)
                .ThenInclude(a => a.Student)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (room is null)
        {
            return NotFound();
        }

        var userId = User.Identity?.IsAuthenticated == true ? _userManager.GetUserId(User) : null;

        var model = new RoomDetailsViewModel
        {
            Room = room,
            Residents = room.CurrentResidents.ToList(),
            RankedApplicants = await _roomQuery.GetRankedApplicantsAsync(id, userId),
            RuleDescription = _priority.RuleDescription,
            DecidedRequests = await _db.AllocationRequests
                .AsNoTracking()
                .Include(r => r.Members)
                    .ThenInclude(m => m.Student)
                .Where(r => r.RoomId == id && r.Status != RequestStatus.Pending)
                .OrderByDescending(r => r.DecisionAt)
                .Take(5)
                .ToListAsync(),
            IsAuthenticated = User.Identity?.IsAuthenticated == true,
            IsStudent = User.Identity?.IsAuthenticated == true && User.IsInRole(Roles.Student)
        };

        if (model.IsStudent && userId is not null)
        {
            await PopulateViewerEligibilityAsync(model, room, userId);
        }
        else if (!model.IsAuthenticated)
        {
            model.BlockReason = "Sign in as a student to apply for this room.";
        }

        return View(model);
    }

    
    private async Task PopulateViewerEligibilityAsync(
        RoomDetailsViewModel model, Room room, string userId)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
        {
            return;
        }

        model.ViewerLivesHere = room.Allocations.Any(a => a.IsActive && a.StudentId == userId);

        model.ViewerHasPendingRequest = await _db.AllocationRequests
            .AnyAsync(r => r.RoomId == room.Id
                        && r.Status == RequestStatus.Pending
                        && r.Members.Any(m => m.StudentId == userId));

        var isHoused = await _db.RoomAllocations
            .AnyAsync(a => a.StudentId == userId && a.IsActive);

        if (model.ViewerLivesHere)
        {
            model.BlockReason = "You already live in this room.";
            return;
        }

        if (isHoused)
        {
            model.BlockReason = "You already hold a room. Ask the provost to release it before applying elsewhere.";
            return;
        }

        if (!user.HasApplicationReadyProfile())
        {
            model.BlockReason = "Complete your profile — including your CGPA — before applying.";
            return;
        }

        if (!room.IsActive)
        {
            model.BlockReason = "This room is not open for allocation.";
            return;
        }

        if (room.AvailableBeds < 1)
        {
            model.BlockReason = "This room is full.";
            return;
        }

        if (model.ViewerHasPendingRequest)
        {
            model.BlockReason = "You already have a pending request for this room.";
            return;
        }

        model.CanApplyIndividually = true;

       
        var group = await _db.StudentGroups
            .AsNoTracking()
            .Include(g => g.Members)
                .ThenInclude(m => m.Student)
            .Where(g => g.LeaderId == userId
                     && (g.Status == GroupStatus.Forming || g.Status == GroupStatus.Ready))
            .OrderByDescending(g => g.CreatedAt)
            .FirstOrDefaultAsync();

        if (group is null || !group.CanApply)
        {
            return;
        }

        model.EligibleGroupId = group.Id;
        model.EligibleGroupName = group.Name;
        model.EligibleGroupSize = group.AcceptedCount;
        model.CanApplyAsGroup = room.SupportsGroupApplication
                                && room.AvailableBeds >= group.AcceptedCount;
    }


    [HttpGet]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Manage(int? floor, RoomType? type, string? search)
    {
        var query = _db.Rooms
            .AsNoTracking()
            .Include(r => r.Hall)
            .Include(r => r.Allocations)
            .AsQueryable();

        if (floor.HasValue)
        {
            query = query.Where(r => r.Floor == floor.Value);
        }

        if (type.HasValue)
        {
            query = query.Where(r => r.RoomType == type.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(r => r.RoomNumber.Contains(term));
        }

        var model = new RoomManagementViewModel
        {
            Rooms = await query.OrderBy(r => r.Floor).ThenBy(r => r.RoomNumber).ToListAsync(),
            PendingCounts = await _roomQuery.GetPendingCountsAsync(),
            FloorFilter = floor,
            TypeFilter = type,
            Search = search,
            AvailableFloors = await _db.Rooms
                .AsNoTracking()
                .Select(r => r.Floor)
                .Distinct()
                .OrderBy(f => f)
                .ToListAsync()
        };

        return View(model);
    }

    [HttpGet]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Create()
    {
        var halls = await _db.Halls.AsNoTracking().OrderBy(h => h.Name).ToListAsync();

        return View("Edit", new RoomEditViewModel
        {
            Halls = halls,
            HallId = halls.FirstOrDefault()?.Id ?? 0,
            IsActive = true
        });
    }

    [HttpGet]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Edit(int id)
    {
        var room = await _db.Rooms
            .AsNoTracking()
            .Include(r => r.Allocations)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (room is null)
        {
            return NotFound();
        }

        return View(new RoomEditViewModel
        {
            Id = room.Id,
            HallId = room.HallId,
            RoomNumber = room.RoomNumber,
            Floor = room.Floor,
            Capacity = room.Capacity,
            RoomType = room.RoomType,
            MonthlyRent = room.MonthlyRent,
            HasAttachedBathroom = room.HasAttachedBathroom,
            HasBalcony = room.HasBalcony,
            Description = room.Description,
            IsActive = room.IsActive,
            OccupiedBeds = room.OccupiedBeds,
            Halls = await _db.Halls.AsNoTracking().OrderBy(h => h.Name).ToListAsync()
        });
    }

    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(RoomEditViewModel model)
    {
        model.Halls = await _db.Halls.AsNoTracking().OrderBy(h => h.Name).ToListAsync();

        if (!ModelState.IsValid)
        {
            return View("Edit", model);
        }

        var roomNumber = model.RoomNumber.Trim();

        var duplicate = await _db.Rooms.AnyAsync(r =>
            r.Id != model.Id && r.HallId == model.HallId && r.RoomNumber == roomNumber);

        if (duplicate)
        {
            ModelState.AddModelError(nameof(model.RoomNumber),
                "That room number already exists in this hall.");
            return View("Edit", model);
        }

        if (model.Id == 0)
        {
            _db.Rooms.Add(new Room
            {
                HallId = model.HallId,
                RoomNumber = roomNumber,
                Floor = model.Floor,
                Capacity = model.Capacity,
                RoomType = model.RoomType,
                MonthlyRent = model.MonthlyRent,
                HasAttachedBathroom = model.HasAttachedBathroom,
                HasBalcony = model.HasBalcony,
                Description = model.Description,
                IsActive = model.IsActive,
                CreatedAt = DateTime.UtcNow
            });

            await _db.SaveChangesAsync();
            TempData["Success"] = $"Room {roomNumber} created.";
            return RedirectToAction(nameof(Manage));
        }

        var room = await _db.Rooms
            .Include(r => r.Allocations)
            .FirstOrDefaultAsync(r => r.Id == model.Id);

        if (room is null)
        {
            return NotFound();
        }

       
        if (model.Capacity < room.OccupiedBeds)
        {
            ModelState.AddModelError(nameof(model.Capacity),
                $"{room.OccupiedBeds} bed(s) are occupied, so capacity cannot drop below {room.OccupiedBeds}.");
            model.OccupiedBeds = room.OccupiedBeds;
            return View("Edit", model);
        }

        room.HallId = model.HallId;
        room.RoomNumber = roomNumber;
        room.Floor = model.Floor;
        room.Capacity = model.Capacity;
        room.RoomType = model.RoomType;
        room.MonthlyRent = model.MonthlyRent;
        room.HasAttachedBathroom = model.HasAttachedBathroom;
        room.HasBalcony = model.HasBalcony;
        room.Description = model.Description;
        room.IsActive = model.IsActive;

        await _db.SaveChangesAsync();

        TempData["Success"] = $"Room {roomNumber} updated.";
        return RedirectToAction(nameof(Manage));
    }


    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleActive(int id)
    {
        var room = await _db.Rooms
            .Include(r => r.Allocations)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (room is null)
        {
            return NotFound();
        }

        if (room.IsActive && room.OccupiedBeds > 0)
        {
            TempData["Error"] =
                $"Room {room.RoomNumber} still has {room.OccupiedBeds} resident(s). "
                + "Release the beds before closing it.";
            return RedirectToAction(nameof(Manage));
        }

        room.IsActive = !room.IsActive;
        await _db.SaveChangesAsync();

        TempData["Success"] = room.IsActive
            ? $"Room {room.RoomNumber} reopened for allocation."
            : $"Room {room.RoomNumber} closed for allocation.";

        return RedirectToAction(nameof(Manage));
    }
}

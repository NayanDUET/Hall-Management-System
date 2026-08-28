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

[Authorize(Roles = Roles.Student)]
public class ApplicationsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IAllocationService _allocation;
    private readonly IPriorityService _priority;

    public ApplicationsController(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        IAllocationService allocation,
        IPriorityService priority)
    {
        _db = db;
        _userManager = userManager;
        _allocation = allocation;
        _priority = priority;
    }

   
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApplyIndividual(ApplyIndividualViewModel model)
    {
        var userId = _userManager.GetUserId(User);
        if (userId is null)
        {
            return Challenge();
        }

        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Your application could not be read. Please try again.";
            return RedirectToAction("Details", "Rooms", new { id = model.RoomId });
        }

        var result = await _allocation.SubmitIndividualRequestAsync(
            userId, model.RoomId, Clean(model.Note));

        if (result.Succeeded)
        {
            TempData["Success"] = result.SuccessMessage;
            return RedirectToAction(nameof(Mine));
        }

        TempData["Error"] = result.Error;
        return RedirectToAction("Details", "Rooms", new { id = model.RoomId });
    }

   
    [HttpGet]
    public async Task<IActionResult> ApplyGroup(int groupId, int? roomId)
    {
        var userId = _userManager.GetUserId(User);
        if (userId is null)
        {
            return Challenge();
        }

        var group = await _db.StudentGroups
            .AsNoTracking()
            .Include(g => g.Members)
                .ThenInclude(m => m.Student)
            .FirstOrDefaultAsync(g => g.Id == groupId);

        if (group is null)
        {
            return NotFound();
        }

        if (group.LeaderId != userId)
        {
            return Forbid();
        }

        if (!group.CanApply)
        {
            TempData["Error"] = "This group is not ready to apply yet.";
            return RedirectToAction("Details", "Groups", new { id = groupId });
        }

        var model = new ApplyGroupViewModel
        {
            GroupId = group.Id,
            GroupName = group.Name,
            GroupSize = group.AcceptedCount,
            AverageCgpa = group.AverageCgpa ?? 0m,
            RoomId = roomId ?? 0,
            EligibleRooms = await GetRoomsFittingAsync(group.AcceptedCount)
        };

        if (model.EligibleRooms.Count == 0)
        {
            TempData["Error"] =
                $"No open room currently has {group.AcceptedCount} free bed(s).";
            return RedirectToAction("Details", "Groups", new { id = groupId });
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApplyGroup(ApplyGroupViewModel model)
    {
        var userId = _userManager.GetUserId(User);
        if (userId is null)
        {
            return Challenge();
        }

        if (!ModelState.IsValid)
        {
            await RepopulateAsync(model, userId);
            return View(model);
        }

        var result = await _allocation.SubmitGroupRequestAsync(
            userId, model.GroupId, model.RoomId, Clean(model.Note));

        if (result.Succeeded)
        {
            TempData["Success"] = result.SuccessMessage;
            return RedirectToAction(nameof(Mine));
        }

        ModelState.AddModelError(string.Empty, result.Error!);
        await RepopulateAsync(model, userId);
        return View(model);
    }

  

    [HttpGet]
    public async Task<IActionResult> Mine()
    {
        var userId = _userManager.GetUserId(User);
        if (userId is null)
        {
            return Challenge();
        }

        var requests = await _db.AllocationRequests
            .AsNoTracking()
            .Include(r => r.Room)
                .ThenInclude(room => room!.Hall)
            .Include(r => r.StudentGroup)
            .Include(r => r.Members)
                .ThenInclude(m => m.Student)
            .Where(r => r.Members.Any(m => m.StudentId == userId))
            .OrderByDescending(r => r.SubmittedAt)
            .ToListAsync();

        var rows = new List<MyRequestRowViewModel>(requests.Count);

        
        var pendingRoomIds = requests
            .Where(r => r.Status == RequestStatus.Pending)
            .Select(r => r.RoomId)
            .Distinct()
            .ToList();

        var queues = new Dictionary<int, List<int>>();

        if (pendingRoomIds.Count > 0)
        {
            var pendingForRooms = await _priority
                .RankQuery(_db.AllocationRequests
                    .AsNoTracking()
                    .Where(r => r.Status == RequestStatus.Pending
                             && pendingRoomIds.Contains(r.RoomId)))
                .Select(r => new { r.Id, r.RoomId })
                .ToListAsync();

            foreach (var roomId in pendingRoomIds)
            {
                queues[roomId] = pendingForRooms
                    .Where(r => r.RoomId == roomId)
                    .Select(r => r.Id)
                    .ToList();
            }
        }

        foreach (var request in requests)
        {
            var row = new MyRequestRowViewModel
            {
                Request = request,
                CanWithdraw = request.Status == RequestStatus.Pending
                              && request.RequestedById == userId
            };

            if (request.Status == RequestStatus.Pending
                && queues.TryGetValue(request.RoomId, out var queue))
            {
                var index = queue.IndexOf(request.Id);
                row.RankPosition = index >= 0 ? index + 1 : null;
                row.Competitors = queue.Count;
            }

            rows.Add(row);
        }

        return View(new MyRequestsViewModel
        {
            Requests = rows,
            RuleDescription = _priority.RuleDescription,
            CurrentAllocation = await _db.RoomAllocations
                .AsNoTracking()
                .Include(a => a.Room)
                    .ThenInclude(r => r!.Hall)
                .FirstOrDefaultAsync(a => a.StudentId == userId && a.IsActive)
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        var userId = _userManager.GetUserId(User);
        if (userId is null)
        {
            return Challenge();
        }

        var result = await _allocation.CancelAsync(id, userId);

        if (result.Succeeded)
        {
            TempData["Success"] = result.SuccessMessage;
        }
        else
        {
            TempData["Error"] = result.Error;
        }

        return RedirectToAction(nameof(Mine));
    }

  

    private static string? Clean(string? note) =>
        string.IsNullOrWhiteSpace(note) ? null : note.Trim();

    private async Task RepopulateAsync(ApplyGroupViewModel model, string userId)
    {
        var group = await _db.StudentGroups
            .AsNoTracking()
            .Include(g => g.Members)
                .ThenInclude(m => m.Student)
            .FirstOrDefaultAsync(g => g.Id == model.GroupId && g.LeaderId == userId);

        if (group is null)
        {
            model.EligibleRooms = Array.Empty<Room>();
            return;
        }

        model.GroupName = group.Name;
        model.GroupSize = group.AcceptedCount;
        model.AverageCgpa = group.AverageCgpa ?? 0m;
        model.EligibleRooms = await GetRoomsFittingAsync(group.AcceptedCount);
    }

    private async Task<List<Room>> GetRoomsFittingAsync(int beds)
    {
        var rooms = await _db.Rooms
            .AsNoTracking()
            .Include(r => r.Hall)
            .Include(r => r.Allocations)
            .Where(r => r.IsActive && r.Capacity >= beds && r.Capacity > 1)
            .OrderBy(r => r.Floor)
            .ThenBy(r => r.RoomNumber)
            .ToListAsync();

        return rooms.Where(r => r.AvailableBeds >= beds).ToList();
    }
}

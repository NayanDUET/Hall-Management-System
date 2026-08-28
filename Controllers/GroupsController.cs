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
public class GroupsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IGroupService _groups;

    public GroupsController(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        IGroupService groups)
    {
        _db = db;
        _userManager = userManager;
        _groups = groups;
    }

   

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var userId = _userManager.GetUserId(User);
        if (userId is null)
        {
            return Challenge();
        }

        var user = await _userManager.GetUserAsync(User);

        var model = new GroupIndexViewModel
        {
            LedGroups = await _db.StudentGroups
                .AsNoTracking()
                .Include(g => g.Members)
                    .ThenInclude(m => m.Student)
                .Where(g => g.LeaderId == userId && g.Status != GroupStatus.Disbanded)
                .OrderByDescending(g => g.CreatedAt)
                .ToListAsync(),

            MemberGroups = await _db.StudentGroups
                .AsNoTracking()
                .Include(g => g.Members)
                    .ThenInclude(m => m.Student)
                .Include(g => g.Leader)
                .Where(g => g.LeaderId != userId
                         && g.Status != GroupStatus.Disbanded
                         && g.Members.Any(m => m.StudentId == userId
                                           && m.Status == GroupMemberStatus.Accepted))
                .OrderByDescending(g => g.CreatedAt)
                .ToListAsync(),

            PendingInvitations = await _db.GroupMembers
                .AsNoTracking()
                .Include(m => m.Group)
                    .ThenInclude(g => g!.Leader)
      
                .Where(m => m.StudentId == userId
                         && m.Status == GroupMemberStatus.Invited
                         && m.Group!.Status != GroupStatus.Disbanded)
                .OrderByDescending(m => m.InvitedAt)
                .ToListAsync()
        };

       
        if (user is not null && !user.HasApplicationReadyProfile())
        {
            model.CannotCreateReason = "Complete your profile — including your CGPA — before forming a group.";
        }
        else if (await _db.RoomAllocations.AnyAsync(a => a.StudentId == userId && a.IsActive))
        {
            model.CannotCreateReason = "You already hold a room, so there is nothing to group for.";
        }
        else if (await _db.GroupMembers.AnyAsync(m => m.StudentId == userId
                                                   && m.Status == GroupMemberStatus.Accepted
                                                   && m.Group!.Status != GroupStatus.Disbanded))
        {
            model.CannotCreateReason = "You are already in an active group. Leave or disband it first.";
        }
        else
        {
            model.CanCreateGroup = true;
        }

        return View(model);
    }



    [HttpGet]
    public IActionResult Create() => View(new CreateGroupViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateGroupViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var userId = _userManager.GetUserId(User);
        if (userId is null)
        {
            return Challenge();
        }

        var result = await _groups.CreateGroupAsync(userId, model.Name, model.TargetSize, model.Note);

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return View(model);
        }

        TempData["Success"] = result.SuccessMessage;
        return RedirectToAction(nameof(Index));
    }

 

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var userId = _userManager.GetUserId(User);
        if (userId is null)
        {
            return Challenge();
        }

        var group = await _db.StudentGroups
            .AsNoTracking()
            .Include(g => g.Leader)
            .Include(g => g.Members)
                .ThenInclude(m => m.Student)
            .Include(g => g.AllocationRequests)
                .ThenInclude(r => r.Room)
            .FirstOrDefaultAsync(g => g.Id == id);

        if (group is null)
        {
            return NotFound();
        }

        var membership = group.Members.FirstOrDefault(m =>
            m.StudentId == userId
            && (m.Status == GroupMemberStatus.Invited || m.Status == GroupMemberStatus.Accepted));

        if (membership is null)
        {
            return Forbid();
        }

        var model = new GroupDetailsViewModel
        {
            Group = group,
            ViewerIsLeader = group.LeaderId == userId,
            ViewerMembership = membership,
            Requests = group.AllocationRequests
                .OrderByDescending(r => r.SubmittedAt)
                .ToList()
        };

        if (model.ViewerIsLeader)
        {
            if (group.CanApply)
            {
                model.EligibleRooms = await GetRoomsFittingAsync(group.AcceptedCount);

                if (model.EligibleRooms.Count == 0)
                {
                    model.ApplyBlockReason =
                        $"No open room currently has {group.AcceptedCount} free bed(s). Check back later.";
                }
            }
            else
            {
                model.ApplyBlockReason = DescribeApplyBlocker(group);
            }
        }

        return View(model);
    }


    private static string DescribeApplyBlocker(StudentGroup group) => group.Status switch
    {
        GroupStatus.Applied => "This group already has a pending application.",
        GroupStatus.Allocated => "This group has been allocated a room.",
        GroupStatus.Disbanded => "This group has been disbanded.",
        _ when group.PendingInviteCount > 0 =>
            $"{group.PendingInviteCount} invitation(s) are still unanswered.",
        _ when group.AcceptedCount < 2 =>
            "You need at least two accepted members before applying as a group.",
        _ => "Every member must complete their profile, including their CGPA, before you can apply."
    };

 

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Invite(int id, string? inviteStudentId)
    {
        var userId = _userManager.GetUserId(User);
        if (userId is null)
        {
            return Challenge();
        }

        var result = await _groups.InviteAsync(id, userId, inviteStudentId ?? string.Empty);

        if (result.Succeeded)
        {
            TempData["Success"] = result.SuccessMessage;
        }
        else
        {
            TempData["Error"] = result.Error;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Respond(int memberId, bool accept)
    {
        var userId = _userManager.GetUserId(User);
        if (userId is null)
        {
            return Challenge();
        }

        var result = await _groups.RespondAsync(memberId, userId, accept);

        if (result.Succeeded)
        {
            TempData["Success"] = result.SuccessMessage;
        }
        else
        {
            TempData["Error"] = result.Error;
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveMember(int memberId, int groupId)
    {
        var userId = _userManager.GetUserId(User);
        if (userId is null)
        {
            return Challenge();
        }

        var result = await _groups.RemoveMemberAsync(memberId, userId);

        if (result.Succeeded)
        {
            TempData["Success"] = result.SuccessMessage;
        }
        else
        {
            TempData["Error"] = result.Error;
        }

        return RedirectToAction(nameof(Details), new { id = groupId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Leave(int id)
    {
        var userId = _userManager.GetUserId(User);
        if (userId is null)
        {
            return Challenge();
        }

        var result = await _groups.LeaveGroupAsync(id, userId);

        if (result.Succeeded)
        {
            TempData["Success"] = result.SuccessMessage;
        }
        else
        {
            TempData["Error"] = result.Error;
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Disband(int id)
    {
        var userId = _userManager.GetUserId(User);
        if (userId is null)
        {
            return Challenge();
        }

        var result = await _groups.DisbandAsync(id, userId);

        if (result.Succeeded)
        {
            TempData["Success"] = result.SuccessMessage;
        }
        else
        {
            TempData["Error"] = result.Error;
        }

        return RedirectToAction(nameof(Index));
    }

    private async Task<List<Room>> GetRoomsFittingAsync(int beds)
    {
        var rooms = await _db.Rooms
            .AsNoTracking()
            .Include(r => r.Hall)
            .Include(r => r.Allocations)
            .Where(r => r.IsActive && r.Capacity > 1 && r.Capacity >= beds)
            .OrderBy(r => r.Floor)
            .ThenBy(r => r.RoomNumber)
            .ToListAsync();

        return rooms.Where(r => r.AvailableBeds >= beds).ToList();
    }
}

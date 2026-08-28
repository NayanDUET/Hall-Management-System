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

public class HomeController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IPriorityService _priority;

    public HomeController(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        IPriorityService priority)
    {
        _db = db;
        _userManager = userManager;
        _priority = priority;
    }

    [AllowAnonymous]
    public async Task<IActionResult> Index()
    {
     
        if (User.Identity?.IsAuthenticated == true && User.IsInRole(Roles.Admin))
        {
            return RedirectToAction(nameof(AdminController.Dashboard), "Admin");
        }

        var hall = await _db.Halls
            .Include(h => h.Rooms)
                .ThenInclude(r => r.Allocations)
            .FirstOrDefaultAsync();

        var rooms = hall?.Rooms.Where(r => r.IsActive).ToList() ?? new List<Room>();

        var model = new HomeIndexViewModel
        {
            Hall = hall,
            RuleDescription = _priority.RuleDescription,
            TotalRooms = rooms.Count,
            TotalBeds = rooms.Sum(r => r.Capacity),
            OccupiedBeds = rooms.Sum(r => r.OccupiedBeds),
            VacantRoomCount = rooms.Count(r => r.AvailableBeds > 0),
            Notices = await _db.Notices
                .Where(n => n.IsPublished && (n.ExpiresAt == null || n.ExpiresAt > DateTime.UtcNow))
                .OrderByDescending(n => n.IsPinned)
                .ThenByDescending(n => n.PublishedAt)
                .Take(4)
                .ToListAsync()
        };

        if (User.Identity?.IsAuthenticated == true)
        {
            var user = await _userManager.GetUserAsync(User);

            if (user is not null)
            {
                model.IsStudent = User.IsInRole(Roles.Student);
                model.CurrentUser = user;
                model.ProfileIncomplete = !user.HasApplicationReadyProfile();

                model.CurrentAllocation = await _db.RoomAllocations
                    .Include(a => a.Room)
                        .ThenInclude(r => r!.Hall)
                    .FirstOrDefaultAsync(a => a.StudentId == user.Id && a.IsActive);

                model.PendingRequestCount = await _db.AllocationRequests
                    .CountAsync(r => r.Status == RequestStatus.Pending
                                  && r.Members.Any(m => m.StudentId == user.Id));

                model.PendingInvitationCount = await _db.GroupMembers
                    .CountAsync(m => m.StudentId == user.Id && m.Status == GroupMemberStatus.Invited);

                model.OpenComplaintCount = await _db.Complaints
                    .CountAsync(c => c.StudentId == user.Id
                                  && (c.Status == ComplaintStatus.Open
                                   || c.Status == ComplaintStatus.InProgress));

                model.ActiveGroup = await _db.StudentGroups
                    .Include(g => g.Members)
                        .ThenInclude(m => m.Student)
                    .Where(g => g.Status != GroupStatus.Disbanded
                             && g.Members.Any(m => m.StudentId == user.Id
                                               && m.Status == GroupMemberStatus.Accepted))
                    .OrderByDescending(g => g.CreatedAt)
                    .FirstOrDefaultAsync();
            }
        }

        return View(model);
    }

    [AllowAnonymous]
    public IActionResult About() => View();

    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View(new ErrorViewModel
    {
        RequestId = HttpContext.TraceIdentifier
    });


    [AllowAnonymous]
    public IActionResult StatusCodeError(int? code)
    {
        var message = code switch
        {
            404 => "We could not find that page.",
            403 => "You do not have permission to view that page.",
            500 => "Something went wrong on our side.",
            _ => "Something unexpected happened."
        };

        return View("StatusCodeError", new ErrorViewModel { StatusCode = code, Message = message });
    }
}

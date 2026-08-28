using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SHMS.Web.Constants;
using SHMS.Web.Data;
using SHMS.Web.Models;
using SHMS.Web.Models.Enums;
using SHMS.Web.ViewModels;

namespace SHMS.Web.Controllers;


[Authorize]
public class ComplaintsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public ComplaintsController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }



    [HttpGet]
    public async Task<IActionResult> Index(ComplaintStatus? status, ComplaintCategory? category)
    {
      
        if (User.IsInRole(Roles.Admin))
        {
            return RedirectToAction(nameof(Manage));
        }

        var userId = _userManager.GetUserId(User);
        if (userId is null)
        {
            return Challenge();
        }

        var query = _db.Complaints
            .AsNoTracking()
            .Include(c => c.Room)
            .Where(c => c.StudentId == userId);

        if (status.HasValue)
        {
            query = query.Where(c => c.Status == status.Value);
        }

        if (category.HasValue)
        {
            query = query.Where(c => c.Category == category.Value);
        }

        var mine = await query
            .OrderByDescending(c => c.SubmittedAt)
            .ToListAsync();

        var all = await _db.Complaints
            .AsNoTracking()
            .Where(c => c.StudentId == userId)
            .Select(c => c.Status)
            .ToListAsync();

        return View(new ComplaintListViewModel
        {
            Complaints = mine,
            IsAdminView = false,
            StatusFilter = status,
            CategoryFilter = category,
            OpenCount = all.Count(s => s == ComplaintStatus.Open),
            InProgressCount = all.Count(s => s == ComplaintStatus.InProgress),
            ResolvedCount = all.Count(s => s == ComplaintStatus.Resolved || s == ComplaintStatus.Closed)
        });
    }



    [HttpGet]
    [Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> Create()
    {
        var userId = _userManager.GetUserId(User);
        if (userId is null)
        {
            return Challenge();
        }

        var model = new ComplaintCreateViewModel
        {
            Rooms = await GetRoomOptionsAsync(userId)
        };

        var current = await _db.RoomAllocations
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.StudentId == userId && a.IsActive);

        model.RoomId = current?.RoomId;

        return View(model);
    }

    [HttpPost]
    [Authorize(Roles = Roles.Student)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ComplaintCreateViewModel model)
    {
        var userId = _userManager.GetUserId(User);
        if (userId is null)
        {
            return Challenge();
        }

        if (!ModelState.IsValid)
        {
            model.Rooms = await GetRoomOptionsAsync(userId);
            return View(model);
        }

        var complaint = new Complaint
        {
            StudentId = userId,
            RoomId = model.RoomId,
            Title = model.Title.Trim(),
            Description = model.Description.Trim(),
            Category = model.Category,
            Priority = model.Priority,
            Status = ComplaintStatus.Open,
            IsAnonymous = model.IsAnonymous,
            SubmittedAt = DateTime.UtcNow
        };

        _db.Complaints.Add(complaint);
        await _db.SaveChangesAsync();

        TempData["Success"] = "Complaint submitted. The hall office will respond here.";
        return RedirectToAction(nameof(Details), new { id = complaint.Id });
    }



    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var userId = _userManager.GetUserId(User);
        if (userId is null)
        {
            return Challenge();
        }

        var complaint = await _db.Complaints
            .AsNoTracking()
            .Include(c => c.Student)
            .Include(c => c.Room)
                .ThenInclude(r => r!.Hall)
            .Include(c => c.ResolvedBy)
            .FirstOrDefaultAsync(c => c.Id == id);

        if (complaint is null)
        {
            return NotFound();
        }

        var isAdmin = User.IsInRole(Roles.Admin);

      
        if (!isAdmin && complaint.StudentId != userId)
        {
            return Forbid();
        }

        return View(new ComplaintDetailsViewModel
        {
            Complaint = complaint,
            CanRespond = isAdmin,
            Status = complaint.Status,
            Priority = complaint.Priority,
            AdminResponse = complaint.AdminResponse
        });
    }



    [HttpGet]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Manage(
        ComplaintStatus? status,
        ComplaintCategory? category,
        ComplaintPriority? priority,
        string? search)
    {
        var query = _db.Complaints
            .AsNoTracking()
            .Include(c => c.Student)
            .Include(c => c.Room)
            .AsQueryable();

        if (status.HasValue)
        {
            query = query.Where(c => c.Status == status.Value);
        }

        if (category.HasValue)
        {
            query = query.Where(c => c.Category == category.Value);
        }

        if (priority.HasValue)
        {
            query = query.Where(c => c.Priority == priority.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(c => c.Title.Contains(term) || c.Description.Contains(term));
        }


        var complaints = (await query.ToListAsync())
            .OrderByDescending(c => c.Priority)
            .ThenBy(c => c.SubmittedAt)
            .ToList();

        var counts = await _db.Complaints
            .AsNoTracking()
            .Select(c => new { c.Status, c.Priority })
            .ToListAsync();

        return View(new ComplaintListViewModel
        {
            Complaints = complaints,
            IsAdminView = true,
            StatusFilter = status,
            CategoryFilter = category,
            PriorityFilter = priority,
            Search = search,
            OpenCount = counts.Count(c => c.Status == ComplaintStatus.Open),
            InProgressCount = counts.Count(c => c.Status == ComplaintStatus.InProgress),
            ResolvedCount = counts.Count(c => c.Status is ComplaintStatus.Resolved or ComplaintStatus.Closed),
            UrgentOpenCount = counts.Count(c => c.Priority == ComplaintPriority.Urgent
                                             && c.Status is ComplaintStatus.Open or ComplaintStatus.InProgress)
        });
    }

    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Respond(int id, ComplaintDetailsViewModel model)
    {
        var adminId = _userManager.GetUserId(User);
        if (adminId is null)
        {
            return Challenge();
        }

        var complaint = await _db.Complaints.FirstOrDefaultAsync(c => c.Id == id);
        if (complaint is null)
        {
            return NotFound();
        }

        var now = DateTime.UtcNow;
        var wasUnresolved = complaint.Status is not (ComplaintStatus.Resolved or ComplaintStatus.Closed);

        complaint.Status = model.Status;
        complaint.Priority = model.Priority;
        complaint.AdminResponse = string.IsNullOrWhiteSpace(model.AdminResponse)
            ? null
            : model.AdminResponse.Trim();
        complaint.UpdatedAt = now;

        if (model.Status is ComplaintStatus.Resolved or ComplaintStatus.Closed)
        {
           
            if (wasUnresolved || complaint.ResolvedAt is null)
            {
                complaint.ResolvedAt = now;
            }

            complaint.ResolvedById = adminId;
        }
        else
        {
            complaint.ResolvedAt = null;
            complaint.ResolvedById = null;
        }

        await _db.SaveChangesAsync();

        TempData["Success"] = $"Complaint #{complaint.Id} updated to {complaint.Status}.";
        return RedirectToAction(nameof(Details), new { id });
    }


    private async Task<List<Room>> GetRoomOptionsAsync(string userId)
    {
        var ownRoomId = await _db.RoomAllocations
            .AsNoTracking()
            .Where(a => a.StudentId == userId && a.IsActive)
            .Select(a => (int?)a.RoomId)
            .FirstOrDefaultAsync();

        var rooms = await _db.Rooms
            .AsNoTracking()
            .Include(r => r.Hall)
            .Where(r => r.IsActive)
            .OrderBy(r => r.Floor)
            .ThenBy(r => r.RoomNumber)
            .ToListAsync();

        if (ownRoomId is null)
        {
            return rooms;
        }

        return rooms
            .OrderByDescending(r => r.Id == ownRoomId.Value)
            .ThenBy(r => r.Floor)
            .ThenBy(r => r.RoomNumber)
            .ToList();
    }
}

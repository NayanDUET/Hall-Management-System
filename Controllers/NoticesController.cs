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

public class NoticesController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public NoticesController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

  

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Index(NoticeCategory? category, string? search)
    {
        var isAdmin = User.Identity?.IsAuthenticated == true && User.IsInRole(Roles.Admin);
        var now = DateTime.UtcNow;

        var query = _db.Notices
            .AsNoTracking()
            .Include(n => n.CreatedBy)
            .AsQueryable();

       
        if (!isAdmin)
        {
            query = query.Where(n => n.IsPublished
                                  && n.PublishedAt <= now
                                  && (n.ExpiresAt == null || n.ExpiresAt > now));
        }

        if (category.HasValue)
        {
            query = query.Where(n => n.Category == category.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(n => n.Title.Contains(term) || n.Content.Contains(term));
        }

        var notices = await query
            .OrderByDescending(n => n.IsPinned)
            .ThenByDescending(n => n.PublishedAt)
            .ToListAsync();

        return View(new NoticeListViewModel
        {
            Notices = notices,
            IsAdminView = isAdmin,
            CategoryFilter = category,
            Search = search
        });
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Details(int id)
    {
        var notice = await _db.Notices
            .Include(n => n.CreatedBy)
            .FirstOrDefaultAsync(n => n.Id == id);

        if (notice is null)
        {
            return NotFound();
        }

        var isAdmin = User.Identity?.IsAuthenticated == true && User.IsInRole(Roles.Admin);

        if (!isAdmin && !notice.IsLive)
        {
            return NotFound();
        }

       
        if (!isAdmin)
        {
            notice.ViewCount++;

            try
            {
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                
            }
        }

        return View(notice);
    }

   

    [HttpGet]
    [Authorize(Roles = Roles.Admin)]
    public IActionResult Create() => View("Edit", new NoticeEditViewModel());

    [HttpGet]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Edit(int id)
    {
        var notice = await _db.Notices.AsNoTracking().FirstOrDefaultAsync(n => n.Id == id);
        if (notice is null)
        {
            return NotFound();
        }

        return View(new NoticeEditViewModel
        {
            Id = notice.Id,
            Title = notice.Title,
            Content = notice.Content,
            Category = notice.Category,
            IsPinned = notice.IsPinned,
            IsPublished = notice.IsPublished,
            ExpiresAt = notice.ExpiresAt
        });
    }

    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(NoticeEditViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View("Edit", model);
        }

        var adminId = _userManager.GetUserId(User);
        var now = DateTime.UtcNow;

        if (model.ExpiresAt.HasValue && model.ExpiresAt.Value <= now)
        {
            ModelState.AddModelError(nameof(model.ExpiresAt), "The expiry date must be in the future.");
            return View("Edit", model);
        }

        if (model.Id == 0)
        {
            _db.Notices.Add(new Notice
            {
                Title = model.Title.Trim(),
                Content = model.Content.Trim(),
                Category = model.Category,
                IsPinned = model.IsPinned,
                IsPublished = model.IsPublished,
                PublishedAt = now,
                ExpiresAt = model.ExpiresAt,
                CreatedById = adminId,
                CreatedAt = now
            });

            await _db.SaveChangesAsync();

            TempData["Success"] = model.IsPublished
                ? "Notice published to the board."
                : "Notice saved as a draft.";

            return RedirectToAction(nameof(Index));
        }

        var notice = await _db.Notices.FirstOrDefaultAsync(n => n.Id == model.Id);
        if (notice is null)
        {
            return NotFound();
        }

       
        if (!notice.IsPublished && model.IsPublished)
        {
            notice.PublishedAt = now;
        }

        notice.Title = model.Title.Trim();
        notice.Content = model.Content.Trim();
        notice.Category = model.Category;
        notice.IsPinned = model.IsPinned;
        notice.IsPublished = model.IsPublished;
        notice.ExpiresAt = model.ExpiresAt;
        notice.UpdatedAt = now;

        await _db.SaveChangesAsync();

        TempData["Success"] = "Notice updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TogglePin(int id)
    {
        var notice = await _db.Notices.FirstOrDefaultAsync(n => n.Id == id);
        if (notice is null)
        {
            return NotFound();
        }

        notice.IsPinned = !notice.IsPinned;
        notice.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        TempData["Success"] = notice.IsPinned ? "Notice pinned." : "Notice unpinned.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var notice = await _db.Notices.FirstOrDefaultAsync(n => n.Id == id);
        if (notice is null)
        {
            return NotFound();
        }

        _db.Notices.Remove(notice);
        await _db.SaveChangesAsync();

        TempData["Success"] = "Notice deleted.";
        return RedirectToAction(nameof(Index));
    }
}

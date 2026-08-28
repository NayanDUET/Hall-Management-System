using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SHMS.Web.Models;
using SHMS.Web.Models.Enums;
using RoleNames = SHMS.Web.Constants.Roles;

namespace SHMS.Web.Data;


public static class DbSeeder
{
    public static async Task InitializeAsync(IServiceProvider services, IConfiguration configuration)
    {
        using var scope = services.CreateScope();
        var provider = scope.ServiceProvider;

        var logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger("DbSeeder");
        var db = provider.GetRequiredService<ApplicationDbContext>();
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = provider.GetRequiredService<RoleManager<IdentityRole>>();

        if (configuration.GetValue("Database:ApplyMigrationsOnStartup", true))
        {
            try
            {
                await db.Database.MigrateAsync();
                logger.LogInformation("Database migrations applied.");
            }
            catch (Exception ex)
            {
                logger.LogError(
                    ex,
                    "Could not migrate the database. If no migration exists yet, run "
                    + "\"dotnet ef migrations add InitialCreate\" then \"dotnet ef database update\".");
                return;
            }
        }

        await SeedRolesAsync(roleManager, logger);
        var admin = await SeedAdminAsync(userManager, configuration, logger);

        if (!configuration.GetValue("Database:SeedSampleData", true))
        {
            logger.LogInformation("Sample data seeding is disabled.");
            return;
        }

        var hall = await SeedHallAsync(db, configuration, admin, logger);
        await SeedRoomsAsync(db, hall, logger);
        await SeedStudentsAsync(userManager, logger);
        await SeedNoticesAsync(db, admin, logger);
    }

    

    private static async Task SeedRolesAsync(RoleManager<IdentityRole> roleManager, ILogger logger)
    {
        foreach (var role in RoleNames.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
                logger.LogInformation("Created role {Role}.", role);
            }
        }
    }

    private static async Task<ApplicationUser> SeedAdminAsync(
        UserManager<ApplicationUser> userManager, IConfiguration configuration, ILogger logger)
    {
        var email = configuration["SeedAdmin:Email"] ?? "provost@shms.edu";
        var password = configuration["SeedAdmin:Password"] ?? "Provost@2026";
        var fullName = configuration["SeedAdmin:FullName"] ?? "Hall Provost";

        var admin = await userManager.FindByEmailAsync(email);
        if (admin is not null)
        {
            return admin;
        }

        admin = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = fullName,
            IsActive = true,
            ProfileCompleted = true,
            CreatedAt = DateTime.UtcNow
        };

        var result = await userManager.CreateAsync(admin, password);
        if (!result.Succeeded)
        {
            var errors = string.Join("; ", result.Errors.Select(e => e.Description));
            logger.LogError("Failed to create the seed admin account: {Errors}", errors);
            throw new InvalidOperationException($"Could not create the seed admin account: {errors}");
        }

        await userManager.AddToRoleAsync(admin, RoleNames.Admin);
        logger.LogWarning(
            "Seeded provost account {Email} with the password from configuration. Change it after first login.",
            email);

        return admin;
    }

    private static async Task<Hall> SeedHallAsync(
        ApplicationDbContext db, IConfiguration configuration, ApplicationUser admin, ILogger logger)
    {
        var existing = await db.Halls.FirstOrDefaultAsync();
        if (existing is not null)
        {
            return existing;
        }

        var hall = new Hall
        {
            Name = configuration["Hall:Name"] ?? "Shaheed Tazuddin Ahmad Hall (STA HALL)",
            Code = configuration["Hall:Code"] ?? "STA",
            Address = "North Campus Road, University Area",
            TotalFloors = 4,
            ProvostName = admin.FullName,
            ContactEmail = admin.Email,
            ContactPhone = "+880-1700-000000",
            Description =
                "Residential hall for undergraduate students. Rooms are allocated on academic merit "
                + "through a public, transparent ranking of applications.",
            IsActive = true
        };

        db.Halls.Add(hall);
        await db.SaveChangesAsync();

        logger.LogInformation("Seeded hall {HallName}.", hall.Name);
        return hall;
    }

   
    private static async Task SeedRoomsAsync(ApplicationDbContext db, Hall hall, ILogger logger)
    {
        if (await db.Rooms.AnyAsync(r => r.HallId == hall.Id))
        {
            return;
        }

        var rooms = new List<Room>();

        
        for (var i = 1; i <= 4; i++)
        {
            rooms.Add(new Room
            {
                HallId = hall.Id,
                RoomNumber = $"10{i}",
                Floor = 1,
                Capacity = 1,
                RoomType = RoomType.Single,
                MonthlyRent = 2500m,
                HasAttachedBathroom = true,
                HasBalcony = i <= 2,
                Description = "Single occupancy with attached bathroom.",
                IsActive = true
            });
        }

        foreach (var floor in new[] { 2, 3 })
        {
            for (var i = 1; i <= 5; i++)
            {
                rooms.Add(new Room
                {
                    HallId = hall.Id,
                    RoomNumber = $"{floor}0{i}",
                    Floor = floor,
                    Capacity = 2,
                    RoomType = RoomType.Double,
                    MonthlyRent = 1800m,
                    HasAttachedBathroom = floor == 2,
                    HasBalcony = i == 1,
                    Description = "Two-seat room, shared study desk.",
                    IsActive = true
                });
            }
        }

        
        for (var i = 1; i <= 4; i++)
        {
            rooms.Add(new Room
            {
                HallId = hall.Id,
                RoomNumber = $"40{i}",
                Floor = 4,
                Capacity = 4,
                RoomType = RoomType.Quad,
                MonthlyRent = 1200m,
                HasAttachedBathroom = false,
                HasBalcony = i <= 2,
                Description = "Four-seat room with bunk beds and shared corridor bathroom.",
                IsActive = true
            });
        }

        
        rooms.Add(new Room
        {
            HallId = hall.Id,
            RoomNumber = "405",
            Floor = 4,
            Capacity = 4,
            RoomType = RoomType.Quad,
            MonthlyRent = 1200m,
            Description = "Closed for renovation.",
            IsActive = false
        });

        db.Rooms.AddRange(rooms);
        await db.SaveChangesAsync();

        logger.LogInformation("Seeded {Count} rooms for {HallName}.", rooms.Count, hall.Name);
    }


    private static async Task SeedStudentsAsync(UserManager<ApplicationUser> userManager, ILogger logger)
    {
        const string demoPassword = "Student@2026";

        var samples = new (string StudentId, string Name, string Dept, int Semester, decimal Cgpa)[]
        {
            ("CSE-2021-001", "Nayan Ahmed",        "Computer Science & Engineering", 7, 3.92m),
            ("CSE-2021-002", "Rifat Hossain",      "Computer Science & Engineering", 7, 3.71m),
            ("CSE-2021-003", "Sabrina Khatun",     "Computer Science & Engineering", 7, 3.88m),
            ("EEE-2021-011", "Tanvir Islam",       "Electrical & Electronic Engineering", 6, 3.45m),
            ("EEE-2021-012", "Mehedi Hasan",       "Electrical & Electronic Engineering", 6, 3.60m),
            ("BBA-2022-045", "Farhana Akter",      "Business Administration", 5, 3.35m),
            ("BBA-2022-046", "Imran Kabir",        "Business Administration", 5, 3.12m),
            ("CIV-2020-078", "Shakib Rahman",      "Civil Engineering", 8, 3.55m),
            ("CIV-2020-079", "Nusrat Jahan",       "Civil Engineering", 8, 3.79m),
            ("MAT-2022-020", "Arif Chowdhury",     "Mathematics", 4, 2.95m)
        };

        var created = 0;

        foreach (var (studentId, name, dept, semester, cgpa) in samples)
        {
            var email = $"{studentId.ToLowerInvariant()}@student.shms.edu";

            if (await userManager.FindByEmailAsync(email) is not null)
            {
                continue;
            }

            var student = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FullName = name,
                StudentId = studentId,
                Department = dept,
                Semester = semester,
                Year = (int)Math.Ceiling(semester / 2.0),
                CGPA = cgpa,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            student.RefreshProfileCompletion();

            var result = await userManager.CreateAsync(student, demoPassword);
            if (result.Succeeded)
            {
                await userManager.AddToRoleAsync(student, RoleNames.Student);
                created++;
            }
            else
            {
                logger.LogWarning(
                    "Could not seed student {StudentId}: {Errors}",
                    studentId,
                    string.Join("; ", result.Errors.Select(e => e.Description)));
            }
        }

        if (created > 0)
        {
            logger.LogInformation(
                "Seeded {Count} sample students (password: {Password}).", created, demoPassword);
        }
    }

    private static async Task SeedNoticesAsync(
        ApplicationDbContext db, ApplicationUser admin, ILogger logger)
    {
        if (await db.Notices.AnyAsync())
        {
            return;
        }

        var now = DateTime.UtcNow;

        db.Notices.AddRange(
            new Notice
            {
                Title = "Room allocation for the new session is now open",
                Content =
                    "Applications for the upcoming session are open in the Room Directory. "
                    + "Requests are ranked publicly by the number of beds filled and then by CGPA, "
                    + "so you can see exactly where you stand at any time.\n\n"
                    + "Complete your profile — including your CGPA — before applying. Students "
                    + "planning to share a room should form a group first so they are considered together.",
                Category = NoticeCategory.Allocation,
                IsPinned = true,
                IsPublished = true,
                PublishedAt = now.AddDays(-2),
                CreatedById = admin.Id,
                CreatedAt = now.AddDays(-2)
            },
            new Notice
            {
                Title = "Water supply maintenance on the fourth floor",
                Content =
                    "The fourth-floor water line will be shut off on Saturday from 9:00 to 14:00 "
                    + "for pump replacement. Please store water in advance. Room 405 remains closed "
                    + "for renovation until further notice.",
                Category = NoticeCategory.Maintenance,
                IsPinned = false,
                IsPublished = true,
                PublishedAt = now.AddDays(-1),
                ExpiresAt = now.AddDays(14),
                CreatedById = admin.Id,
                CreatedAt = now.AddDays(-1)
            },
            new Notice
            {
                Title = "Hall night and cultural programme",
                Content =
                    "The annual hall night will be held next month in the central courtyard. "
                    + "Residents interested in performing should register at the hall office. "
                    + "Details of the schedule will follow on this board.",
                Category = NoticeCategory.Event,
                IsPinned = false,
                IsPublished = true,
                PublishedAt = now.AddHours(-6),
                CreatedById = admin.Id,
                CreatedAt = now.AddHours(-6)
            });

        await db.SaveChangesAsync();
        logger.LogInformation("Seeded notice board entries.");
    }
}

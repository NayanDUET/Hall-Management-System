using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SHMS.Web.Models;

namespace SHMS.Web.Data;


public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Hall> Halls => Set<Hall>();
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<RoomAllocation> RoomAllocations => Set<RoomAllocation>();
    public DbSet<StudentGroup> StudentGroups => Set<StudentGroup>();
    public DbSet<GroupMember> GroupMembers => Set<GroupMember>();
    public DbSet<AllocationRequest> AllocationRequests => Set<AllocationRequest>();
    public DbSet<AllocationRequestMember> AllocationRequestMembers => Set<AllocationRequestMember>();
    public DbSet<Complaint> Complaints => Set<Complaint>();
    public DbSet<Notice> Notices => Set<Notice>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        ConfigureIdentity(builder);
        ConfigureHall(builder);
        ConfigureRoom(builder);
        ConfigureRoomAllocation(builder);
        ConfigureStudentGroup(builder);
        ConfigureGroupMember(builder);
        ConfigureAllocationRequest(builder);
        ConfigureAllocationRequestMember(builder);
        ConfigureComplaint(builder);
        ConfigureNotice(builder);
    }

    private static void ConfigureIdentity(ModelBuilder builder)
    {
        builder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(u => u.FullName).IsRequired().HasMaxLength(120);
            entity.Property(u => u.StudentId).HasMaxLength(30);
            entity.Property(u => u.Department).HasMaxLength(100);
            entity.Property(u => u.HomeAddress).HasMaxLength(500);

            
            entity.Property(u => u.CGPA).HasPrecision(3, 2);

            entity.HasIndex(u => u.StudentId)
                  .IsUnique()
                  .HasFilter("[StudentId] IS NOT NULL")
                  .HasDatabaseName("IX_AspNetUsers_StudentId_Unique");

            entity.HasIndex(u => u.Department).HasDatabaseName("IX_AspNetUsers_Department");
        });

      
        builder.Entity<ApplicationUser>().ToTable("AspNetUsers");
        builder.Entity<IdentityRole>().ToTable("AspNetRoles");
        builder.Entity<IdentityUserRole<string>>().ToTable("AspNetUserRoles");
        builder.Entity<IdentityUserClaim<string>>().ToTable("AspNetUserClaims");
        builder.Entity<IdentityUserLogin<string>>().ToTable("AspNetUserLogins");
        builder.Entity<IdentityRoleClaim<string>>().ToTable("AspNetRoleClaims");
        builder.Entity<IdentityUserToken<string>>().ToTable("AspNetUserTokens");
    }

  
    private static void ConfigureHall(ModelBuilder builder)
    {
        builder.Entity<Hall>(entity =>
        {
            entity.ToTable("Halls");
            entity.HasKey(h => h.Id);

            entity.Property(h => h.Name).IsRequired().HasMaxLength(150);
            entity.Property(h => h.Code).IsRequired().HasMaxLength(20);
            entity.Property(h => h.Address).HasMaxLength(300);
            entity.Property(h => h.ProvostName).HasMaxLength(120);
            entity.Property(h => h.ContactEmail).HasMaxLength(120);
            entity.Property(h => h.ContactPhone).HasMaxLength(30);
            entity.Property(h => h.Description).HasMaxLength(1000);

            entity.HasIndex(h => h.Code).IsUnique().HasDatabaseName("IX_Halls_Code_Unique");
        });
    }

 
    private static void ConfigureRoom(ModelBuilder builder)
    {
        builder.Entity<Room>(entity =>
        {
            entity.ToTable("Rooms", t => t.HasCheckConstraint("CK_Rooms_Capacity_Positive", "[Capacity] >= 1"));
            entity.HasKey(r => r.Id);

            entity.Property(r => r.RoomNumber).IsRequired().HasMaxLength(20);
            entity.Property(r => r.Description).HasMaxLength(500);
            entity.Property(r => r.MonthlyRent).HasPrecision(10, 2);

            entity.Property(r => r.RoomType).HasConversion<string>().HasMaxLength(20);

           
            entity.HasIndex(r => new { r.HallId, r.RoomNumber })
                  .IsUnique()
                  .HasDatabaseName("IX_Rooms_Hall_RoomNumber_Unique");

            entity.HasIndex(r => r.Floor).HasDatabaseName("IX_Rooms_Floor");

            entity.HasOne(r => r.Hall)
                  .WithMany(h => h.Rooms)
                  .HasForeignKey(r => r.HallId)
                  .OnDelete(DeleteBehavior.Restrict);
        });
    }


    private static void ConfigureRoomAllocation(ModelBuilder builder)
    {
        builder.Entity<RoomAllocation>(entity =>
        {
            entity.ToTable("RoomAllocations");
            entity.HasKey(a => a.Id);

            entity.Property(a => a.StudentId).IsRequired().HasMaxLength(450);
            entity.Property(a => a.BedLabel).HasMaxLength(20);
            entity.Property(a => a.Remarks).HasMaxLength(500);

     
            entity.HasIndex(a => a.StudentId)
                  .IsUnique()
                  .HasFilter("[IsActive] = 1")
                  .HasDatabaseName("IX_RoomAllocations_ActiveStudent_Unique");

            entity.HasIndex(a => new { a.RoomId, a.IsActive })
                  .HasDatabaseName("IX_RoomAllocations_Room_IsActive");

         
            entity.HasOne(a => a.Room)
                  .WithMany(r => r.Allocations)
                  .HasForeignKey(a => a.RoomId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(a => a.Student)
                  .WithMany(u => u.Allocations)
                  .HasForeignKey(a => a.StudentId)
                  .OnDelete(DeleteBehavior.Restrict);

            
            entity.HasOne(a => a.AllocationRequest)
                  .WithMany(r => r.ResultingAllocations)
                  .HasForeignKey(a => a.AllocationRequestId)
                  .OnDelete(DeleteBehavior.Restrict);
        });
    }


    private static void ConfigureStudentGroup(ModelBuilder builder)
    {
        builder.Entity<StudentGroup>(entity =>
        {
            entity.ToTable("StudentGroups", t => t.HasCheckConstraint("CK_StudentGroups_TargetSize", "[TargetSize] >= 2"));
            entity.HasKey(g => g.Id);

            entity.Property(g => g.Name).IsRequired().HasMaxLength(100);
            entity.Property(g => g.LeaderId).IsRequired().HasMaxLength(450);
            entity.Property(g => g.Note).HasMaxLength(500);
            entity.Property(g => g.Status).HasConversion<string>().HasMaxLength(20);

            entity.HasIndex(g => g.LeaderId).HasDatabaseName("IX_StudentGroups_LeaderId");
            entity.HasIndex(g => g.Status).HasDatabaseName("IX_StudentGroups_Status");

            entity.HasOne(g => g.Leader)
                  .WithMany(u => u.LedGroups)
                  .HasForeignKey(g => g.LeaderId)
                  .OnDelete(DeleteBehavior.Restrict);
        });
    }

-
    private static void ConfigureGroupMember(ModelBuilder builder)
    {
        builder.Entity<GroupMember>(entity =>
        {
            entity.ToTable("GroupMembers");
            entity.HasKey(m => m.Id);

            entity.Property(m => m.StudentId).IsRequired().HasMaxLength(450);
            entity.Property(m => m.Status).HasConversion<string>().HasMaxLength(20);

            
            entity.HasIndex(m => new { m.StudentGroupId, m.StudentId })
                  .IsUnique()
                  .HasDatabaseName("IX_GroupMembers_Group_Student_Unique");

            entity.HasIndex(m => m.StudentId).HasDatabaseName("IX_GroupMembers_StudentId");

            entity.HasOne(m => m.Group)
                  .WithMany(g => g.Members)
                  .HasForeignKey(m => m.StudentGroupId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(m => m.Student)
                  .WithMany(u => u.GroupMemberships)
                  .HasForeignKey(m => m.StudentId)
                  .OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureAllocationRequest(ModelBuilder builder)
    {
        builder.Entity<AllocationRequest>(entity =>
        {
            entity.ToTable("AllocationRequests", t => t.HasCheckConstraint(
                "CK_AllocationRequests_BedsRequested", "[BedsRequested] >= 1"));
            entity.HasKey(r => r.Id);

            entity.Property(r => r.RequestedById).IsRequired().HasMaxLength(450);
            entity.Property(r => r.DecidedById).HasMaxLength(450);
            entity.Property(r => r.ApplicantNote).HasMaxLength(500);
            entity.Property(r => r.DecisionNote).HasMaxLength(500);
            entity.Property(r => r.PriorityScore).HasPrecision(3, 2);
            entity.Property(r => r.RequestType).HasConversion<string>().HasMaxLength(20);
            entity.Property(r => r.Status).HasConversion<string>().HasMaxLength(20);

            entity.HasIndex(r => new { r.RoomId, r.Status, r.BedsRequested, r.PriorityScore })
                  .HasDatabaseName("IX_AllocationRequests_Ranking");

            entity.HasIndex(r => r.Status).HasDatabaseName("IX_AllocationRequests_Status");
            entity.HasIndex(r => r.RequestedById).HasDatabaseName("IX_AllocationRequests_RequestedById");

            entity.HasOne(r => r.Room)
                  .WithMany(room => room.AllocationRequests)
                  .HasForeignKey(r => r.RoomId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.StudentGroup)
                  .WithMany(g => g.AllocationRequests)
                  .HasForeignKey(r => r.StudentGroupId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.RequestedBy)
                  .WithMany(u => u.SubmittedRequests)
                  .HasForeignKey(r => r.RequestedById)
                  .OnDelete(DeleteBehavior.Restrict);

         
            entity.HasOne(r => r.DecidedBy)
                  .WithMany()
                  .HasForeignKey(r => r.DecidedById)
                  .OnDelete(DeleteBehavior.Restrict);
        });
    }

 
    private static void ConfigureAllocationRequestMember(ModelBuilder builder)
    {
        builder.Entity<AllocationRequestMember>(entity =>
        {
            entity.ToTable("AllocationRequestMembers");
            entity.HasKey(m => m.Id);

            entity.Property(m => m.StudentId).IsRequired().HasMaxLength(450);
            entity.Property(m => m.DepartmentSnapshot).HasMaxLength(100);
            entity.Property(m => m.CgpaSnapshot).HasPrecision(3, 2);

            entity.HasIndex(m => new { m.AllocationRequestId, m.StudentId })
                  .IsUnique()
                  .HasDatabaseName("IX_AllocationRequestMembers_Request_Student_Unique");

            entity.HasIndex(m => m.StudentId).HasDatabaseName("IX_AllocationRequestMembers_StudentId");

            entity.HasOne(m => m.AllocationRequest)
                  .WithMany(r => r.Members)
                  .HasForeignKey(m => m.AllocationRequestId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(m => m.Student)
                  .WithMany(u => u.RequestMemberships)
                  .HasForeignKey(m => m.StudentId)
                  .OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureComplaint(ModelBuilder builder)
    {
        builder.Entity<Complaint>(entity =>
        {
            entity.ToTable("Complaints");
            entity.HasKey(c => c.Id);

            entity.Property(c => c.StudentId).IsRequired().HasMaxLength(450);
            entity.Property(c => c.ResolvedById).HasMaxLength(450);
            entity.Property(c => c.Title).IsRequired().HasMaxLength(150);
            entity.Property(c => c.Description).IsRequired().HasMaxLength(2000);
            entity.Property(c => c.AdminResponse).HasMaxLength(2000);
            entity.Property(c => c.Category).HasConversion<string>().HasMaxLength(20);
            entity.Property(c => c.Priority).HasConversion<string>().HasMaxLength(20);
            entity.Property(c => c.Status).HasConversion<string>().HasMaxLength(20);

            entity.HasIndex(c => new { c.Status, c.Priority })
                  .HasDatabaseName("IX_Complaints_Status_Priority");
            entity.HasIndex(c => c.StudentId).HasDatabaseName("IX_Complaints_StudentId");

            entity.HasOne(c => c.Student)
                  .WithMany(u => u.Complaints)
                  .HasForeignKey(c => c.StudentId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(c => c.ResolvedBy)
                  .WithMany()
                  .HasForeignKey(c => c.ResolvedById)
                  .OnDelete(DeleteBehavior.Restrict);

           
            entity.HasOne(c => c.Room)
                  .WithMany()
                  .HasForeignKey(c => c.RoomId)
                  .OnDelete(DeleteBehavior.SetNull);
        });
    }

    private static void ConfigureNotice(ModelBuilder builder)
    {
        builder.Entity<Notice>(entity =>
        {
            entity.ToTable("Notices");
            entity.HasKey(n => n.Id);

            entity.Property(n => n.Title).IsRequired().HasMaxLength(200);
            entity.Property(n => n.Content).IsRequired().HasMaxLength(5000);
            entity.Property(n => n.CreatedById).HasMaxLength(450);
            entity.Property(n => n.Category).HasConversion<string>().HasMaxLength(20);

           
            entity.HasIndex(n => new { n.IsPublished, n.IsPinned, n.PublishedAt })
                  .HasDatabaseName("IX_Notices_Board");

           
            entity.HasOne(n => n.CreatedBy)
                  .WithMany()
                  .HasForeignKey(n => n.CreatedById)
                  .OnDelete(DeleteBehavior.SetNull);
        });
    }
}

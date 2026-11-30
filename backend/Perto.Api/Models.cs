using Microsoft.EntityFrameworkCore;

namespace Perto.Api;

public class User
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Plan
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public DateTime? EventDate { get; set; }
    public string InviteCode { get; set; } = "";
    public Guid OwnerId { get; set; }
    public User Owner { get; set; } = null!;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<PlanMember> Members { get; set; } = [];
    public List<PlanItem> Items { get; set; } = [];
    public List<Expense> Expenses { get; set; } = [];
}

public class PlanMember
{
    public Guid PlanId { get; set; }
    public Plan Plan { get; set; } = null!;
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public DateTime JoinedAt { get; set; } = DateTime.UtcNow;
}

public class PlanItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlanId { get; set; }
    public Plan Plan { get; set; } = null!;
    public string Name { get; set; } = "";
    public bool Done { get; set; }
    public Guid? AssignedToUserId { get; set; }
}

public class Expense
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlanId { get; set; }
    public Plan Plan { get; set; } = null!;
    public string Description { get; set; } = "";
    public decimal Amount { get; set; }
    public Guid PaidByUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class PertoDb(DbContextOptions<PertoDb> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Plan> Plans => Set<Plan>();
    public DbSet<PlanMember> Members => Set<PlanMember>();
    public DbSet<PlanItem> Items => Set<PlanItem>();
    public DbSet<Expense> Expenses => Set<Expense>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>().HasIndex(x => x.Email).IsUnique();
        b.Entity<Plan>().HasIndex(x => x.InviteCode).IsUnique();
        b.Entity<PlanMember>().HasKey(x => new { x.PlanId, x.UserId });
        b.Entity<PlanMember>().HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Plan>().HasOne(x => x.Owner).WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Expense>().Property(x => x.Amount).HasPrecision(12, 2);
    }
}

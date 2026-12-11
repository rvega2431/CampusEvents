using CampusEvents.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(
        DbContextOptions<ApplicationDbContext> options) : base(options)
    {
    }

    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Event> Events => Set<Event>();
    public DbSet<Registration> Registrations => Set<Registration>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(user => user.DisplayName).IsRequired();
        });

        modelBuilder.Entity<Category>(entity =>
        {
            entity.Property(category => category.Name).IsRequired();
        });

        modelBuilder.Entity<Event>(entity =>
        {
            entity.Property(item => item.Title).IsRequired();
            entity.Property(item => item.Description).IsRequired();
            entity.Property(item => item.Location).IsRequired();

            entity.HasOne(item => item.Category)
                .WithMany(category => category.Events)
                .HasForeignKey(item => item.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(item => item.Organizer)
                .WithMany(user => user.OrganizedEvents)
                .HasForeignKey(item => item.OrganizerId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.ToTable("Events", table =>
            {
                table.HasCheckConstraint(
                    "CK_Events_StartBeforeEnd",
                    "[StartDateTime] < [EndDateTime]");

                table.HasCheckConstraint(
                    "CK_Events_CapacityPositive",
                    "[Capacity] > 0");
            });
        });

        modelBuilder.Entity<Registration>(entity =>
        {
            entity.HasOne(item => item.User)
                .WithMany()
                .HasForeignKey(item => item.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(item => item.Event)
                .WithMany()
                .HasForeignKey(item => item.EventId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(item => item.EventId);
            entity.HasIndex(item => new { item.UserId, item.EventId }).IsUnique();
        });
    }
}
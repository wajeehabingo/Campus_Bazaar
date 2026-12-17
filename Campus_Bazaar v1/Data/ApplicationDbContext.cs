using Campus_Bazaar_v1.Models;
using Microsoft.EntityFrameworkCore;

namespace Campus_Bazaar_v1.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<Department> Departments => Set<Department>();
        public DbSet<User> Users => Set<User>();
        public DbSet<Course> Courses => Set<Course>();
        public DbSet<Resource> Resources => Set<Resource>();
        public DbSet<ResourceRating> ResourceRatings => Set<ResourceRating>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<Department>(entity =>
            {
                entity.ToTable("Departments");
                entity.HasKey(d => d.DepartmentId);
                entity.Property(d => d.DepartmentCode).HasMaxLength(10).IsRequired();
                entity.Property(d => d.DepartmentName).HasMaxLength(100).IsRequired();
                entity.HasIndex(d => d.DepartmentCode).IsUnique();
            });

            modelBuilder.Entity<User>(entity =>
            {
                entity.ToTable("Users");
                entity.HasKey(u => u.UserId);
                entity.Property(u => u.FullName).HasMaxLength(150);
                entity.Property(u => u.RegistrationNumber).HasMaxLength(50).IsRequired();
                entity.Property(u => u.Email).HasMaxLength(150).IsRequired();
                entity.Property(u => u.PasswordHash).HasMaxLength(255).IsRequired();
                entity.Property(u => u.Role).HasMaxLength(30).IsRequired();
                entity.Property(u => u.AccountStatus).HasMaxLength(30).IsRequired();
                entity.Property(u => u.CreatedAt).IsRequired();

                entity.HasIndex(u => u.RegistrationNumber).IsUnique();
                entity.HasIndex(u => u.Email).IsUnique();

                entity.HasOne(u => u.Department)
                    .WithMany(d => d.Users)
                    .HasForeignKey(u => u.DepartmentId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<Course>(entity =>
            {
                entity.ToTable("Courses");
                entity.HasKey(c => c.CourseId);
                entity.Property(c => c.CourseCode).HasMaxLength(20).IsRequired();
                entity.Property(c => c.CourseName).HasMaxLength(100).IsRequired();

                entity.HasIndex(c => c.CourseCode).IsUnique();

                entity.HasOne(c => c.Department)
                    .WithMany(d => d.Courses)
                    .HasForeignKey(c => c.DepartmentId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<ResourceRating>(entity =>
            {
                entity.ToTable("ResourceRatings");
                entity.HasKey(rating => rating.RatingId);
                entity.Property(rating => rating.ReviewerName).HasMaxLength(120).IsRequired();
                entity.Property(rating => rating.Comment).HasMaxLength(1000).IsRequired();
                entity.HasIndex(rating => new { rating.ResourceId, rating.UserId }).IsUnique();
                entity.HasOne(rating => rating.Resource)
                    .WithMany()
                    .HasForeignKey(rating => rating.ResourceId)
                    .OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(rating => rating.User)
                    .WithMany()
                    .HasForeignKey(rating => rating.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<Resource>(entity =>
            {
                entity.ToTable("Resources");
                entity.HasKey(r => r.ResourceId);
                entity.Property(r => r.Title).HasMaxLength(200).IsRequired();
                entity.Property(r => r.Description);
                entity.Property(r => r.StorageKey).HasMaxLength(500).IsRequired();
                entity.Property(r => r.FileType).HasMaxLength(20).IsRequired();
                entity.Property(r => r.FileSize).IsRequired();
                entity.Property(r => r.FileHash).HasMaxLength(64);
                entity.Property(r => r.Status).HasColumnName("Status").HasMaxLength(20).IsRequired();
                entity.Property(r => r.CreatedAt).HasColumnName("CreatedAt").IsRequired();

                entity.HasIndex(r => r.CourseId);
                entity.HasIndex(r => r.UploadedByUserId);
                entity.HasIndex(r => r.Status);
                entity.HasIndex(r => r.CreatedAt);

                entity.HasOne(r => r.Course)
                    .WithMany(c => c.Resources)
                    .HasForeignKey(r => r.CourseId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(r => r.Uploader)
                    .WithMany(u => u.UploadedResources)
                    .HasForeignKey(r => r.UploadedByUserId)
                    .OnDelete(DeleteBehavior.Restrict);
            });
        }
    }
}

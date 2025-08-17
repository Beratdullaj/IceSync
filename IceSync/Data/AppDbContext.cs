using IceSync.Models;
using Microsoft.EntityFrameworkCore;

namespace IceSync.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Workflow> Workflows => Set<Workflow>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Workflow>(e =>
        {
            e.HasKey(x => x.WorkflowId);
            e.Property(x => x.WorkflowName).HasMaxLength(256);
            e.Property(x => x.MultiExecBehavior).HasMaxLength(64);
        });
    }
}

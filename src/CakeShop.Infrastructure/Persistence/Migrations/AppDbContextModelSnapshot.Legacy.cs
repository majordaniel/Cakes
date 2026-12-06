using Microsoft.EntityFrameworkCore;

namespace CakeShop.Infrastructure.Persistence.Migrations;

partial class AppDbContextModelSnapshot
{
    // Earlier hand-authored migrations delegate their target model to this shared snapshot.
    internal static void BuildSnapshotModel(ModelBuilder modelBuilder) => new SnapshotBuilder().Build(modelBuilder);

    private sealed class SnapshotBuilder : AppDbContextModelSnapshot
    {
        public void Build(ModelBuilder modelBuilder) => BuildModel(modelBuilder);
    }
}

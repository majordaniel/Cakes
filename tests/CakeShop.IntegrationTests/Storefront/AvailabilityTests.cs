using CakeShop.Application.Abstractions;
using CakeShop.Application.Storefront;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Common;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Storefront;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace CakeShop.IntegrationTests.Storefront;

public sealed class AvailabilityTests
{
    [Fact]
    public void TenantOwnedCapacityReservationHasGlobalQueryFilter()
    {
        var tenant = new TenantContext(); tenant.Set("availability.local", Guid.NewGuid());
        using var db = Fixture.ContextFor("filter-check", tenant);
        Assert.NotNull(db.Model.FindEntityType(typeof(CapacityReservation))?.GetQueryFilter());
        Assert.All(db.Model.GetEntityTypes().Where(x => typeof(ITenantEntity).IsAssignableFrom(x.ClrType)),
            entity => Assert.NotNull(entity.GetQueryFilter()));
    }

    [Fact]
    public async Task AvailabilityHonoursLeadTimeAndOpeningHours()
    {
        var fixture = await Fixture.CreateAsync(leadHours: 48);
        var response = await fixture.Service.GetAvailabilityAsync(new(fixture.Branch.Id, fixture.Product.Id.ToString(), fixture.Tomorrow), default);
        Assert.NotNull(response);
        Assert.DoesNotContain(response.Dates, x => x.Date == fixture.Tomorrow);
        var earliestExpected = fixture.Tomorrow.AddDays(3);
        response = await fixture.Service.GetAvailabilityAsync(new(fixture.Branch.Id, fixture.Product.Id.ToString(), earliestExpected), default);
        Assert.NotNull(response);
        var earliest = Assert.Single(response.Dates.Where(x => x.Date == earliestExpected));
        Assert.Equal(fixture.Slot.Id, Assert.Single(earliest.TimeSlots).Id);
    }

    [Fact]
    public async Task AvailabilityExcludesBranchHoliday()
    {
        var fixture = await Fixture.CreateAsync();
        fixture.Db.BranchHolidays.Add(new BranchHoliday { BranchId = fixture.Branch.Id, Name = "Closed", StartsOn = fixture.Tomorrow, EndsOn = fixture.Tomorrow });
        await fixture.Db.SaveChangesAsync();
        var response = await fixture.Service.GetAvailabilityAsync(new(fixture.Branch.Id, fixture.Product.Id.ToString(), fixture.Tomorrow), default);
        Assert.NotNull(response);
        Assert.DoesNotContain(response.Dates, x => x.Date == fixture.Tomorrow);
    }

    [Fact]
    public async Task ReservationFailsWhenDailyCapacityIsFull()
    {
        var fixture = await Fixture.CreateAsync(capacity: 1);
        var first = await fixture.Service.ReserveAsync(fixture.Reservation(), default);
        Assert.NotNull(first);
        var second = await fixture.Service.ReserveAsync(fixture.Reservation(), default);
        Assert.Null(second);
    }

    [Fact]
    public async Task ConcurrentReservationsDoNotOverbookCapacity()
    {
        var fixture = await Fixture.CreateAsync(capacity: 1);
        var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(fixture.DatabaseName).Options;
        var attempts = Enumerable.Range(0, 2).Select(async _ =>
        {
            await using var db = new AppDbContext(options, fixture.Tenant, new TestUser());
            return await new AvailabilityService(db, fixture.Configuration).ReserveAsync(fixture.Reservation(), default);
        });
        var results = await Task.WhenAll(attempts);
        Assert.Single(results.Where(x => x is not null));
    }

    private sealed class Fixture
    {
        private Fixture(string databaseName, TenantContext tenant, AppDbContext db, IConfiguration configuration, Branch branch, Product product, TimeSlot slot, DateOnly tomorrow)
        { DatabaseName = databaseName; Tenant = tenant; Db = db; Configuration = configuration; Branch = branch; Product = product; Slot = slot; Tomorrow = tomorrow; }
        public string DatabaseName { get; }
        public TenantContext Tenant { get; }
        public AppDbContext Db { get; }
        public IConfiguration Configuration { get; }
        public Branch Branch { get; }
        public Product Product { get; }
        public TimeSlot Slot { get; }
        public DateOnly Tomorrow { get; }
        public AvailabilityService Service => new(Db, Configuration);
        public CapacityReservationRequest Reservation() => new(Branch.Id, Tomorrow, Slot.Id, Product.Id.ToString());

        public static async Task<Fixture> CreateAsync(int leadHours = 0, int capacity = 5)
        {
            var tenant = new TenantContext(); var tenantId = Guid.NewGuid(); tenant.Set("availability.local", tenantId);
            var name = $"availability-{Guid.NewGuid():N}";
            var options = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(name).Options;
            var db = new AppDbContext(options, tenant, new TestUser());
            var branch = new Branch { Name = "Main", Code = "MAIN" };
            var product = new Product { Name = "Cake", Slug = "cake", BasePrice = 1000m, LeadTimeHours = leadHours };
            var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Africa/Lagos")));
            var tomorrow = today.AddDays(1);
            var slot = new TimeSlot { BranchId = branch.Id, StartsAt = new TimeOnly(10, 0), EndsAt = new TimeOnly(11, 0), MaxOrders = 5 };
            var hours = Enum.GetValues<DayOfWeek>().Select(day => new BranchOpeningHours
                { BranchId = branch.Id, DayOfWeek = day, OpensAt = new TimeOnly(9, 0), ClosesAt = new TimeOnly(17, 0) });
            var capacities = Enum.GetValues<DayOfWeek>().Select(day => new BranchCapacity
                { BranchId = branch.Id, DefaultDayOfWeek = day, CapacityUnits = capacity });
            db.AddRange(new Tenant { Id = tenantId, Name = "Tenant", Slug = "tenant", TimeZone = "Africa/Lagos" }, branch, product, slot);
            db.AddRange(hours);
            db.AddRange(capacities);
            db.BranchCapacities.Add(new BranchCapacity { BranchId = branch.Id, CapacityDate = tomorrow, CapacityUnits = capacity });
            db.BranchProducts.Add(new BranchProduct { BranchId = branch.Id, ProductId = product.Id, IsAvailable = true });
            await db.SaveChangesAsync();
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Availability:ReservationMinutes"] = "15" }).Build();
            return new(name, tenant, db, configuration, branch, product, slot, tomorrow);
        }

        public static AppDbContext ContextFor(string name, TenantContext tenant) => new(
            new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(name).Options, tenant, new TestUser());
    }

    private sealed class TestUser : ICurrentUser { public string? UserId => null; }
}

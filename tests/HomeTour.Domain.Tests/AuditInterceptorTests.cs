using HomeTour.Application.Abstractions;
using HomeTour.Domain.Common;
using HomeTour.Infrastructure.Persistence.Interceptors;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Domain.Tests;

public class AuditInterceptorTests
{
    private class Thing : BaseEntity { public string Name { get; set; } = ""; }

    private class TestDb(DbContextOptions<TestDb> o) : DbContext(o)
    {
        public DbSet<Thing> Things => Set<Thing>();
    }

    private class FakeClock : IClock
    {
        public DateTime Now { get; set; }
        public DateOnly Today => DateOnly.FromDateTime(Now);
    }

    private class FakeUser(Guid? id) : ICurrentUser
    {
        public Guid? UserId { get; } = id;
        public bool IsAuthenticated => UserId.HasValue;
    }

    private static TestDb Create(string name, FakeClock clock, Guid? user) =>
        new(new DbContextOptionsBuilder<TestDb>()
            .UseInMemoryDatabase(name)
            .AddInterceptors(new AuditInterceptor(clock, new FakeUser(user)))
            .Options);

    [Fact]
    public async Task Added_sets_all_audit_fields_and_id()
    {
        var clock = new FakeClock { Now = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) };
        var user = Guid.NewGuid();
        await using var db = Create(Guid.NewGuid().ToString(), clock, user);
        var t = new Thing { Name = "a" };
        db.Things.Add(t);
        await db.SaveChangesAsync();

        t.Id.Should().NotBe(Guid.Empty);
        t.CreatedAt.Should().Be(clock.Now);
        t.UpdatedAt.Should().Be(clock.Now);
        t.CreatedBy.Should().Be(user);
        t.UpdatedBy.Should().Be(user);
    }

    [Fact]
    public void Sync_save_without_user_leaves_by_fields_null()
    {
        var clock = new FakeClock { Now = DateTime.UtcNow };
        using var db = Create(Guid.NewGuid().ToString(), clock, null);
        var t = new Thing();
        db.Things.Add(t);
        db.SaveChanges();

        t.CreatedBy.Should().BeNull();
        t.UpdatedBy.Should().BeNull();
        t.CreatedAt.Should().Be(clock.Now);
    }

    [Fact]
    public async Task Modified_updates_only_updated_fields()
    {
        var name = Guid.NewGuid().ToString();
        var clock = new FakeClock { Now = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) };
        var creator = Guid.NewGuid();
        var editor = Guid.NewGuid();
        Guid id;
        await using (var db = Create(name, clock, creator))
        {
            var t = new Thing { Name = "a" };
            db.Things.Add(t);
            await db.SaveChangesAsync();
            id = t.Id;
        }

        clock.Now = clock.Now.AddDays(1);
        await using (var db = Create(name, clock, editor))
        {
            var t = await db.Things.SingleAsync(x => x.Id == id);
            t.Name = "b";
            t.CreatedBy = Guid.NewGuid(); // tampering must not persist
            await db.SaveChangesAsync();
        }

        await using (var db = Create(name, clock, null))
        {
            var t = await db.Things.SingleAsync(x => x.Id == id);
            t.CreatedBy.Should().Be(creator);
            t.CreatedAt.Should().Be(clock.Now.AddDays(-1));
            t.UpdatedBy.Should().Be(editor);
            t.UpdatedAt.Should().Be(clock.Now);
        }
    }
}

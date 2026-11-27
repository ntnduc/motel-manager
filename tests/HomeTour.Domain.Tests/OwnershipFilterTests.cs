using HomeTour.Application.Abstractions;
using HomeTour.Application.Common.Exceptions;
using HomeTour.Domain.Entities;
using HomeTour.Infrastructure.Persistence;
using HomeTour.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Domain.Tests;

public class OwnershipFilterTests
{
    private class FakeUser(Guid? id) : ICurrentUser
    {
        public Guid? UserId { get; } = id;
        public bool IsAuthenticated => UserId.HasValue;
    }

    private static readonly Guid A = Guid.NewGuid();
    private static readonly Guid B = Guid.NewGuid();

    private static AppDbContext Create(string name, Guid? user) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(name).Options, new FakeUser(user));

    private static (string Db, Guid PropA, Guid PropB) Seed()
    {
        var name = Guid.NewGuid().ToString();
        using var db = Create(name, A);
        var pa = new Property { Id = Guid.NewGuid(), Name = "p", Address = "a", OwnerId = A };
        var pb = new Property { Id = Guid.NewGuid(), Name = "p", Address = "a", OwnerId = B };
        db.Properties.AddRange(pa, pb);
        db.Rooms.AddRange(new Room { Id = Guid.NewGuid(), Name = "r", PropertyId = pa.Id }, new Room { Id = Guid.NewGuid(), Name = "r", PropertyId = pb.Id });
        db.Clients.AddRange(new Client { Id = Guid.NewGuid(), FullName = "c", PhoneNumber = "1", OwnerId = A }, new Client { Id = Guid.NewGuid(), FullName = "c", PhoneNumber = "1", OwnerId = B });
        db.FileCollections.AddRange(
            new FileCollection { Id = Guid.NewGuid(), Name = "f", Category = "x", OwnerId = A },
            new FileCollection { Id = Guid.NewGuid(), Name = "f", Category = "x", OwnerId = A, IsDeleted = true },
            new FileCollection { Id = Guid.NewGuid(), Name = "f", Category = "x", OwnerId = B });
        db.SaveChanges();
        return (name, pa.Id, pb.Id);
    }

    [Fact]
    public async Task User_sees_only_own_rows()
    {
        var (name, pa, _) = Seed();
        await using var db = Create(name, A);
        (await db.Properties.Select(p => p.Id).ToListAsync()).Should().Equal(pa);
        (await db.Rooms.ToListAsync()).Should().ContainSingle().Which.PropertyId.Should().Be(pa);
        (await db.Clients.ToListAsync()).Should().ContainSingle().Which.OwnerId.Should().Be(A);
    }

    [Fact]
    public async Task No_user_sees_nothing()
    {
        var (name, _, _) = Seed();
        await using var db = Create(name, null);
        (await db.Properties.CountAsync()).Should().Be(0);
        (await db.Rooms.CountAsync()).Should().Be(0);
        (await db.Clients.CountAsync()).Should().Be(0);
        (await db.FileCollections.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task IgnoreQueryFilters_returns_everything()
    {
        var (name, _, _) = Seed();
        await using var db = Create(name, A);
        (await db.Properties.IgnoreQueryFilters().CountAsync()).Should().Be(2);
        (await db.Rooms.IgnoreQueryFilters().CountAsync()).Should().Be(2);
        (await db.FileCollections.IgnoreQueryFilters().CountAsync()).Should().Be(3);
    }

    [Fact]
    public async Task FileCollection_hides_deleted_and_foreign()
    {
        var (name, _, _) = Seed();
        await using var db = Create(name, A);
        var rows = await db.FileCollections.ToListAsync();
        rows.Should().ContainSingle();
        rows[0].OwnerId.Should().Be(A);
        rows[0].IsDeleted.Should().BeFalse();
    }

    [Fact]
    public async Task Guard_allows_own_forbids_foreign_and_404s_missing()
    {
        var (name, pa, pb) = Seed();
        await using var db = Create(name, A);
        var guard = new PropertyAccessGuard(db, new FakeUser(A));

        await guard.Invoking(g => g.EnsurePropertyAccessAsync(pa)).Should().NotThrowAsync();
        await guard.Invoking(g => g.EnsurePropertyAccessAsync(pb)).Should().ThrowAsync<ForbiddenException>();
        await guard.Invoking(g => g.EnsurePropertyAccessAsync(Guid.NewGuid())).Should().ThrowAsync<NotFoundException>();
        await new PropertyAccessGuard(db, new FakeUser(null)).Invoking(g => g.EnsurePropertyAccessAsync(pa))
            .Should().ThrowAsync<ForbiddenException>();
    }
}

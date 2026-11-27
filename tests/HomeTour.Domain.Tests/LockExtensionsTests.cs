using HomeTour.Application.Abstractions;
using HomeTour.Domain.Entities;
using HomeTour.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Domain.Tests;

public class LockExtensionsTests
{
    private class FakeUser : ICurrentUser
    {
        public Guid? UserId => null;
        public bool IsAuthenticated => false;
    }

    // Only the no-transaction guard is covered; the FOR UPDATE SQL path needs a real Postgres.
    [Fact]
    public async Task Throws_without_transaction()
    {
        await using var db = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options, new FakeUser());
        var act = () => LockExtensions.LockByIdAsync<Room>(db, Guid.NewGuid());
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*transaction*");
    }
}

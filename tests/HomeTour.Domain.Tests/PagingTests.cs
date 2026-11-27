using HomeTour.Api.Binding;
using HomeTour.Application.Common.Paging;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;

namespace HomeTour.Domain.Tests;

public class PagingTests
{
    private class Item
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string Status { get; set; } = "";
        public DateTime CreatedAt { get; set; }
    }

    private class Db(DbContextOptions<Db> o) : DbContext(o)
    {
        public DbSet<Item> Items => Set<Item>();
    }

    private static async Task<PagedQuery> BindAsync(string qs)
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.QueryString = new QueryString(qs);
        var provider = new EmptyModelMetadataProvider();
        var bc = new DefaultModelBindingContext
        {
            ActionContext = new Microsoft.AspNetCore.Mvc.ActionContext { HttpContext = ctx },
            ModelMetadata = provider.GetMetadataForType(typeof(PagedQuery)),
        };
        await new PagedQueryModelBinder().BindModelAsync(bc);
        return (PagedQuery)bc.Result.Model!;
    }

    [Fact]
    public async Task Binder_binds_acceptance_query()
    {
        var q = await BindAsync("?limit=10&offset=20&globalKey=a&filters[status]=ACTIVE&sort[createdAt]=DESC&sort[name]=asc&sort[x]=bad");
        q.Limit.Should().Be(10);
        q.Offset.Should().Be(20);
        q.GlobalKey.Should().Be("a");
        q.Filters["STATUS"].Should().Be("ACTIVE");
        q.Sort.Should().Equal(new SortField("createdAt", true), new SortField("name", false));
    }

    [Theory]
    [InlineData("", 20, 0)]
    [InlineData("?limit=500", 100, 0)]
    [InlineData("?limit=0&offset=-5", 1, 0)]
    [InlineData("?limit=-3", 1, 0)]
    public async Task Limit_and_offset_clamp(string qs, int limit, int offset)
    {
        var q = await BindAsync(qs);
        q.Limit.Should().Be(limit);
        q.Offset.Should().Be(offset);
    }

    private static Db NewDb()
    {
        var db = new Db(new DbContextOptionsBuilder<Db>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var t = new DateTime(2025, 1, 1);
        for (var i = 1; i <= 10; i++)
            db.Items.Add(new Item { Id = i, Name = "n" + i, Status = i % 2 == 0 ? "ACTIVE" : "OFF", CreatedAt = t.AddDays(i) });
        db.SaveChanges();
        return db;
    }

    private static readonly FilterMap<Item> Filters = new() { ["status"] = (q, v) => q.Where(x => x.Status == v) };
    private static readonly SortMap<Item> Sorts = new() { ["createdAt"] = x => x.CreatedAt, ["id"] = x => x.Id };

    [Fact]
    public async Task ToPagedResult_applies_filter_sort_and_paging()
    {
        using var db = NewDb();
        var q = new PagedQuery { Limit = 2, Offset = 1 };
        q.Filters["Status"] = "ACTIVE";
        q.Sort.Add(new SortField("createdAt", true));

        var r = await db.Items.ToPagedResultAsync(q, Filters, Sorts, s => s.OrderBy(x => x.Id));

        r.Total.Should().Be(5);
        r.Limit.Should().Be(2);
        r.Offset.Should().Be(1);
        r.Items.Select(x => x.Id).Should().Equal(8, 6);
    }

    [Fact]
    public async Task Unknown_filter_and_sort_keys_are_ignored()
    {
        using var db = NewDb();
        var q = new PagedQuery();
        q.Filters["hack"] = "1; DROP TABLE";
        q.Sort.Add(new SortField("nope", true));

        var r = await db.Items.ToPagedResultAsync(q, Filters, Sorts, s => s.OrderBy(x => x.Id));

        r.Total.Should().Be(10);
        r.Items.Select(x => x.Id).Should().Equal(Enumerable.Range(1, 10));
    }
}

using System.Globalization;
using HomeTour.Application.Common.Paging;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace HomeTour.Api.Binding;

/// <summary>Binds limit, offset, globalKey, filters[x]=v and sort[x]=ASC|DESC from the query string.</summary>
public sealed class PagedQueryModelBinder : IModelBinder
{
    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        var q = new PagedQuery();
        foreach (var (rawKey, values) in bindingContext.HttpContext.Request.Query)
        {
            var value = values.ToString();
            if (rawKey.Equals("limit", StringComparison.OrdinalIgnoreCase))
            {
                if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var l)) q.Limit = l;
            }
            else if (rawKey.Equals("offset", StringComparison.OrdinalIgnoreCase))
            {
                if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var o)) q.Offset = o;
            }
            else if (rawKey.Equals("globalKey", StringComparison.OrdinalIgnoreCase))
            {
                q.GlobalKey = string.IsNullOrWhiteSpace(value) ? null : value;
            }
            else if (TryGetInner(rawKey, "filters", out var f))
            {
                if (value.Length > 0) q.Filters[f] = value;
            }
            else if (TryGetInner(rawKey, "sort", out var s))
            {
                // Invalid direction is ignored.
                if (value.Equals("ASC", StringComparison.OrdinalIgnoreCase)) q.Sort.Add(new SortField(s, false));
                else if (value.Equals("DESC", StringComparison.OrdinalIgnoreCase)) q.Sort.Add(new SortField(s, true));
            }
        }

        bindingContext.Result = ModelBindingResult.Success(q);
        return Task.CompletedTask;
    }

    private static bool TryGetInner(string key, string prefix, out string inner)
    {
        inner = "";
        if (key.Length > prefix.Length + 2
            && key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            && key[prefix.Length] == '[' && key[^1] == ']')
        {
            inner = key[(prefix.Length + 1)..^1];
            return inner.Length > 0;
        }
        return false;
    }
}

public sealed class PagedQueryModelBinderProvider : IModelBinderProvider
{
    public IModelBinder? GetBinder(ModelBinderProviderContext context) =>
        context.Metadata.ModelType == typeof(PagedQuery) ? new PagedQueryModelBinder() : null;
}

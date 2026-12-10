using Microsoft.Extensions.Caching.Memory;
using Gms.Data;
using Gms.Infrastructure;
using Gms.Infrastructure.Auth;
using Gms.Models.Entities;

namespace Gms.Services;

public class MenuNode
{
    public int Id { get; init; }
    public string Title { get; init; } = "";
    public string? Icon { get; init; }
    public string? Url { get; init; }
    public List<MenuNode> Children { get; } = [];
    public bool IsActive { get; set; }       // this page is open
    public bool IsOpen { get; set; }         // a page below this group is open
    public bool IsGroup => Url == null;
}

// Everything the page frame (navbar + side menu) needs, built once per request.
public class ShellModel
{
    public string CompanyName { get; init; } = "";
    public string? LogoPath { get; init; }
    public List<MenuNode> Menu { get; init; } = [];
    public string UserName { get; init; } = "";
    public string Role { get; init; } = "";

    public string Initials => string.Concat(UserName.Split(' ', StringSplitOptions.RemoveEmptyEntries)
        .Take(2).Select(p => char.ToUpperInvariant(p[0])));
}

// Builds the side menu from menu_item (global, cached) filtered by the user's View permissions.
public class ShellService(
    IMemoryCache cache, LookupRepository lookups, PermissionService permissions, ICurrentUser me, AppSettings app)
{
    public const int MaxMenuDepth = 4;
    public const string MenuCacheKey = "menu:items";

    public async Task<ShellModel> GetAsync(string currentPath)
    {
        var company = await lookups.GetCompanyAsync(me.TenantId);
        var items = await cache.GetOrCreateAsync(MenuCacheKey, async e =>
        {
            e.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10);
            return (await lookups.ListMenuItemsAsync()).ToList();
        }) ?? [];

        return new ShellModel
        {
            CompanyName = company?.DisplayName ?? app.Name,
            LogoPath = company?.LogoPath,
            Menu = await BuildMenuAsync(items, null, 1, currentPath),
            UserName = me.DisplayName,
            Role = me.Role
        };
    }

    private async Task<List<MenuNode>> BuildMenuAsync(List<MenuItem> all, int? parentId, int depth, string path)
    {
        var result = new List<MenuNode>();
        if (depth > MaxMenuDepth)
            return result;

        foreach (var item in all.Where(i => i.ParentId == parentId).OrderBy(i => i.SortOrder).ThenBy(i => i.Id))
        {
            var node = new MenuNode { Id = item.Id, Title = item.Title, Icon = item.Icon, Url = item.Url };

            if (item.Url == null)
            {
                node.Children.AddRange(await BuildMenuAsync(all, item.Id, depth + 1, path));
                if (node.Children.Count == 0)
                    continue; // group with nothing visible under it
                node.IsOpen = node.Children.Any(c => c.IsActive || c.IsOpen);
            }
            else
            {
                if (item.ModuleId is not int moduleId || !await permissions.HasAsync(moduleId, PermissionAction.View))
                    continue;
                node.IsActive = IsCurrent(item.Url, path);
            }

            result.Add(node);
        }
        return result;
    }

    private static bool IsCurrent(string url, string pathAndQuery)
    {
        var path = pathAndQuery.Split('?')[0];
        return path.Equals(url, StringComparison.OrdinalIgnoreCase)
            || path.StartsWith(url + "/", StringComparison.OrdinalIgnoreCase);
    }
}

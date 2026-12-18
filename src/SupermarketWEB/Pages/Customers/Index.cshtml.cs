using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SupermarketWEB.Data;
using SupermarketWEB.Infrastructure;
using SupermarketWEB.Models;

namespace SupermarketWEB.Pages.Customers;

public class IndexModel(SupermarketContext context) : PageModel
{
    public const int PageSize = 10;

    [BindProperty(SupportsGet = true)]
    public string? Search { get; set; }

    [BindProperty(SupportsGet = true)]
    public int PageNumber { get; set; } = 1;

    public PagedList<Customer> Customers { get; private set; } = null!;

    public async Task OnGetAsync()
    {
        var query = context.Customers.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(Search))
        {
            var term = Search.Trim().ToLowerInvariant();
            query = query.Where(c =>
                SupermarketContext.UnicodeLower(c.DocumentNumber).Contains(term) ||
                SupermarketContext.UnicodeLower(c.FirstName).Contains(term) ||
                SupermarketContext.UnicodeLower(c.LastName).Contains(term) ||
                (c.Email != null && SupermarketContext.UnicodeLower(c.Email).Contains(term)));
        }

        var ordered = query.OrderBy(c => c.LastName).ThenBy(c => c.FirstName);
        Customers = await PagedList<Customer>.CreateAsync(ordered, PageNumber, PageSize);
    }
}

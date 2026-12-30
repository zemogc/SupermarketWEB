using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SupermarketWEB.Data;
using SupermarketWEB.Infrastructure;
using SupermarketWEB.Models;

namespace SupermarketWEB.Pages.Customers;

/// <summary>
/// Lógica común de los formularios de creación y edición de clientes.
/// </summary>
public abstract class CustomerFormPageModel(SupermarketContext context, TimeProvider timeProvider) : PageModel
{
    /// <summary>Nadie que compra en la tienda nació hace más de estos años.</summary>
    private const int MaxAgeYears = 120;

    protected SupermarketContext Context { get; } = context;

    [BindProperty]
    public Customer Customer { get; set; } = new();

    protected async Task<bool> TryApplyFormAsync(Customer customer)
    {
        var bound = await TryUpdateModelAsync(
            customer,
            nameof(Customer),
            c => c.DocumentNumber,
            c => c.FirstName,
            c => c.LastName,
            c => c.Address,
            c => c.Birthday,
            c => c.Phone,
            c => c.Email);

        if (!bound)
        {
            return false;
        }

        customer.DocumentNumber = customer.DocumentNumber.Trim().ToUpperInvariant();
        customer.FirstName = customer.FirstName.Trim();
        customer.LastName = customer.LastName.Trim();
        customer.Email = customer.Email?.Trim().ToLowerInvariant();

        // El día de hoy es el de la zona de la tienda (TimeProvider), como en ventas y reportes.
        var today = timeProvider.Today();
        if (customer.Birthday > today)
        {
            ModelState.AddModelError("Customer.Birthday", "La fecha de nacimiento no puede estar en el futuro.");
            return false;
        }

        // Escribir «26» en el año del campo de fecha da el año 0026: se guardaba un cliente de 2.000 años.
        if (customer.Birthday < today.AddYears(-MaxAgeYears))
        {
            ModelState.AddModelError("Customer.Birthday", "La fecha de nacimiento no es válida.");
            return false;
        }

        var duplicated = await Context.Customers
            .AnyAsync(c => c.Id != customer.Id && c.DocumentNumber == customer.DocumentNumber);

        if (duplicated)
        {
            ModelState.AddModelError("Customer.DocumentNumber", "Ya existe un cliente con este documento.");
            return false;
        }

        return true;
    }
}

using System;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using POSBilling.Data.Context;
using POSBilling.Data.Models;

class Program {
    static void Main() {
        var options = new DbContextOptionsBuilder<POSBillingDbContext>()
            .UseSqlite("Data Source=database/POSBilling.db")
            .Options;
        using var db = new POSBillingDbContext(options);
        try {
            var sales = db.Sales
                .Include(s => s.SaleItems)
                .ThenInclude(si => si.Product)
                .Where(s => s.Status == POSBilling.Common.Enums.SaleStatus.Completed)
                .ToList();
            
            Console.WriteLine($"=== Total Completed Sales: {sales.Count} ===");
            foreach (var s in sales) {
                decimal cost = 0;
                foreach (var item in s.SaleItems) {
                    if (item.Product != null) {
                        cost += item.Quantity * item.Product.PurchasePrice;
                    }
                }
                decimal profit = (s.SubTotal - s.DiscountAmount) - cost;
                Console.WriteLine($"Sale ID: {s.Id} | Invoice: {s.InvoiceNumber} | Date: {s.SaleDate:yyyy-MM-dd HH:mm} | SubTotal: {s.SubTotal} | Discount: {s.DiscountAmount} | Tax: {s.TaxAmount} | Total: {s.TotalAmount} | Cost: {cost} | Profit: {profit}");
            }
        } catch (Exception ex) {
            Console.WriteLine("Error: " + ex.Message);
            if (ex.InnerException != null) Console.WriteLine("Inner: " + ex.InnerException.Message);
        }
    }
}

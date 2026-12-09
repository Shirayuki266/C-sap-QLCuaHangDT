using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PhoneStore.Core.Commerce;
namespace PhoneStore.Infrastructure.Commerce;
// [UC02.01] Đọc tối đa 8 sản phẩm bán chạy trong tháng hiện tại (UTC+7), hoặc tháng gần nhất có đơn HOAN_TAT đã thu COD cho Trang chủ.
public sealed class PublicBestsellerService(BusinessKernel kernel)
{
    public Task<PublicBestsellers> Read()=>kernel.Read<PublicBestsellers>(async()=>
    {
        var db=kernel.Db;
        var eligible=from line in db.OrderLines.AsNoTracking()
                     join order in db.Orders on line.OrderId equals order.Id
                     join payment in db.Payments on order.Id equals payment.OrderId
                     join variant in db.Variants on line.VariantId equals variant.Id
                     join product in db.Products.AsNoTracking() on variant.ProductId equals product.Id
                     where order.Status=="HOAN_TAT"&&payment.Method=="COD"&&payment.Status=="DA_THU"&&payment.Amount==order.Total&&order.CompletedAt!=null
                           &&product.Active&&db.Brands.Any(x=>x.Id==product.BrandId&&x.Active)&&db.Categories.Any(x=>x.Id==product.CategoryId&&x.Active)&&db.Variants.Any(x=>x.ProductId==product.Id&&x.Active)
                     select new{line,order,product};
        async Task<List<PublicBestseller>> QueryMonth(DateOnly monthStart,DateOnly monthEnd)
        {
            var window=DateWindow.Parse(monthStart.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),monthEnd.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture));
            var sales=from item in eligible
                      where item.order.CompletedAt>=window.Start&&item.order.CompletedAt<window.End
                      group item.line by new{item.product.Id,item.product.Name,item.product.ImageUrl} into g
                      select new{ProductId=g.Key.Id,g.Key.Name,g.Key.ImageUrl,Quantity=g.Sum(x=>(long)x.Quantity),Revenue=g.Sum(x=>x.Quantity*x.Price)};
            return await sales.OrderByDescending(x=>x.Quantity).ThenByDescending(x=>x.Revenue).ThenBy(x=>x.ProductId)
                .Select(x=>new PublicBestseller(x.ProductId,x.Name,x.ImageUrl,db.Variants.Where(v=>v.ProductId==x.ProductId&&v.Active).Min(v=>v.Price),x.Quantity))
                .Take(8).ToListAsync();
        }
        var local=DateOnly.FromDateTime(kernel.Now.AddHours(7));var from=new DateOnly(local.Year,local.Month,1);var to=from.AddMonths(1).AddDays(-1);
        var rows=await QueryMonth(from,to);
        if(rows.Count==0)
        {
            var latestCompletedAt=await eligible.MaxAsync(x=>x.order.CompletedAt);
            if(latestCompletedAt.HasValue)
            {
                var fallbackLocal=DateOnly.FromDateTime(latestCompletedAt.Value.AddHours(7));
                from=new DateOnly(fallbackLocal.Year,fallbackLocal.Month,1);to=from.AddMonths(1).AddDays(-1);
                rows=await QueryMonth(from,to);
            }
        }
        return new(from,to,"UTC+07:00",rows);
    });
}

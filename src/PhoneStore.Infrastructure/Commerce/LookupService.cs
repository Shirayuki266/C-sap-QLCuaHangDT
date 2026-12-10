using Microsoft.EntityFrameworkCore;
using PhoneStore.Core.Commerce;
using PhoneStore.Infrastructure.Data;

namespace PhoneStore.Infrastructure.Commerce;

// [UC02.01, UC06.04] Dịch vụ đọc danh sách hãng/danh mục công khai và quản lý danh mục (HANG, DANH_MUC) cho Admin.
public sealed class LookupService(BusinessKernel kernel)
{
    public async Task<List<LookupView>> Public(string kind)
        => await Query(kind).Where(x => x.Active).OrderBy(x => x.Name).ThenBy(x => x.Id).ToListAsync();
    private IQueryable<LookupView> Query(string kind) => kind switch
    {
        "brands" => kernel.Db.Brands.AsNoTracking().Select(x => new LookupView { Id = x.Id, Name = x.Name, Active = x.Active }),
        "categories" => kernel.Db.Categories.AsNoTracking().Select(x => new LookupView { Id = x.Id, Name = x.Name, Active = x.Active }),
        _ => throw Rules.Error("NOT_FOUND", "Không tìm thấy loại danh mục.")
    };
    public Task<Page<LookupView>> List(Actor actor, string kind, string? query = null, int page = 1, int pageSize = 20) => kernel.Read<Page<LookupView>>(async () =>
    {
        await kernel.Require(actor, "ADMIN"); var offset = Rules.Offset(page, pageSize); var text = Rules.Text(query, 100, "Từ khóa", true);
        var rows = Query(kind); if (text.Length != 0) rows = rows.Where(x => x.Name.Contains(text));
        return new(await rows.OrderBy(x => x.Name).ThenBy(x => x.Id).Skip(offset).Take(pageSize).ToListAsync(), await rows.CountAsync(), page, pageSize);
    });
    public Task<int> Save(Actor actor, string kind, int id, LookupInput input) => kernel.Write(async () =>
    {
        await kernel.Require(actor, "ADMIN"); if (id < 0) throw Rules.Error("INVALID_INPUT", "Mã danh mục không hợp lệ.");
        var name = Rules.Text(input.Name, 100, "Tên danh mục");
        if (kind == "brands")
        {
            var row = id == 0 ? new Brand() : await kernel.Db.Brands.FindAsync(id) ?? throw Rules.Error("NOT_FOUND", "Không tìm thấy hãng.");
            row.Name = name; row.Active = input.Active; if (id == 0) kernel.Db.Add(row); await kernel.Db.SaveChangesAsync(); return row.Id;
        }
        if (kind == "categories")
        {
            var row = id == 0 ? new Category() : await kernel.Db.Categories.FindAsync(id) ?? throw Rules.Error("NOT_FOUND", "Không tìm thấy danh mục.");
            row.Name = name; row.Active = input.Active; if (id == 0) kernel.Db.Add(row); await kernel.Db.SaveChangesAsync(); return row.Id;
        }
        throw Rules.Error("NOT_FOUND", "Không tìm thấy loại danh mục.");
    });
    public Task Delete(Actor actor, string kind, int id) => kernel.Write(async () =>
    {
        await kernel.Require(actor, "ADMIN"); if (id <= 0) throw Rules.Error("INVALID_INPUT", "Mã danh mục không hợp lệ.");
        if (kind == "brands")
        {
            var row = await kernel.Db.Brands.FindAsync(id) ?? throw Rules.Error("NOT_FOUND", "Không tìm thấy hãng.");
            if (await kernel.Db.Products.AnyAsync(p => p.BrandId == id)) throw Rules.Error("IN_USE", "Không thể xóa hãng đang có sản phẩm sử dụng.");
            kernel.Db.Brands.Remove(row); await kernel.Db.SaveChangesAsync(); return true;
        }
        if (kind == "categories")
        {
            var row = await kernel.Db.Categories.FindAsync(id) ?? throw Rules.Error("NOT_FOUND", "Không tìm thấy danh mục.");
            if (await kernel.Db.Products.AnyAsync(p => p.CategoryId == id)) throw Rules.Error("IN_USE", "Không thể xóa danh mục đang có sản phẩm sử dụng.");
            kernel.Db.Categories.Remove(row); await kernel.Db.SaveChangesAsync(); return true;
        }
        throw Rules.Error("NOT_FOUND", "Không tìm thấy loại danh mục.");
    });
}

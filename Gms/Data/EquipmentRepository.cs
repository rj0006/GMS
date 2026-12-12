using Dapper;
using Gms.Models.Dto;

namespace Gms.Data;

public class EquipmentRepository(IDbSession db)
{
    private const string Columns =
        "e.id, e.equipment_type_id, t.name, t.category, e.quantity, e.under_repair, e.notes, e.is_active";

    private const string From = "gym_equipment e JOIN equipment_type t ON t.id = e.equipment_type_id";

    private static readonly Dictionary<string, string> SortColumns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["name"] = "t.name", ["category"] = "t.category", ["quantity"] = "e.quantity", ["underRepair"] = "e.under_repair", ["isActive"] = "e.is_active"
    };

    public Task<PagedResponse<EquipmentRow>> ListAsync(long tenantId, PagedRequest req) =>
        db.QueryPagedAsync<EquipmentRow>(
            select: Columns, from: From,
            baseWhere: "e.tenant_id = @TenantId",
            searchWhere: "@Search::text IS NULL OR t.name ILIKE @Search OR t.category ILIKE @Search",
            orderBy: req.OrderBy(SortColumns, "t.category") + ", t.name",
            req, new { TenantId = tenantId });

    public async Task<EquipmentRow?> GetAsync(long tenantId, long id)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QuerySingleOrDefaultAsync<EquipmentRow>(
            $"SELECT {Columns} FROM {From} WHERE e.tenant_id = @TenantId AND e.id = @Id",
            new { TenantId = tenantId, Id = id }, db.Transaction);
    }

    public async Task<IEnumerable<EquipmentTypeRow>> TypesAsync()
    {
        var cn = await db.GetConnectionAsync();
        return await cn.QueryAsync<EquipmentTypeRow>(
            "SELECT id, name, category FROM equipment_type WHERE is_active ORDER BY category, name", transaction: db.Transaction);
    }

    public async Task<bool> TypeExistsAsync(long typeId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteScalarAsync<bool>(
            "SELECT EXISTS (SELECT 1 FROM equipment_type WHERE id = @TypeId AND is_active)", new { TypeId = typeId }, db.Transaction);
    }

    public async Task<bool> TypeUsedAsync(long tenantId, long typeId, long? exceptId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteScalarAsync<bool>(
            "SELECT EXISTS (SELECT 1 FROM gym_equipment WHERE tenant_id = @TenantId AND equipment_type_id = @TypeId AND id <> coalesce(@ExceptId, 0))",
            new { TenantId = tenantId, TypeId = typeId, ExceptId = exceptId }, db.Transaction);
    }

    public async Task<long> InsertAsync(long tenantId, EquipmentSaveRequest req, long byUserId)
    {
        var cn = await db.GetConnectionAsync();
        return await cn.ExecuteScalarAsync<long>(
            """
            INSERT INTO gym_equipment (tenant_id, equipment_type_id, quantity, under_repair, notes, is_active, created_by)
            VALUES (@TenantId, @EquipmentTypeId, @Quantity, @UnderRepair, @Notes, @IsActive, @ByUserId)
            RETURNING id
            """, new { TenantId = tenantId, req.EquipmentTypeId, req.Quantity, req.UnderRepair, req.Notes, req.IsActive, ByUserId = byUserId }, db.Transaction);
    }

    public async Task UpdateAsync(long tenantId, long id, EquipmentSaveRequest req, long byUserId)
    {
        var cn = await db.GetConnectionAsync();
        await cn.ExecuteAsync(
            """
            UPDATE gym_equipment SET equipment_type_id = @EquipmentTypeId, quantity = @Quantity, under_repair = @UnderRepair,
                   notes = @Notes, is_active = @IsActive, modified_by = @ByUserId, modified_at = now()
            WHERE tenant_id = @TenantId AND id = @Id
            """, new { TenantId = tenantId, Id = id, req.EquipmentTypeId, req.Quantity, req.UnderRepair, req.Notes, req.IsActive, ByUserId = byUserId }, db.Transaction);
    }
}

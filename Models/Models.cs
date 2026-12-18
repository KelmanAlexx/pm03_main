namespace VentilationService.Models
{
    public class AuthenticatedUser
    {
        public int Id { get; set; }
        public string Username { get; set; } = "";
        public string FullName { get; set; } = "";
        public string Role { get; set; } = "";
}

public class DashboardStats
{
    public int EquipmentCount { get; set; }
    public int ObjectsCount { get; set; }
    public int OpenRequestsCount { get; set; }
    public int MaintenanceDueCount { get; set; }
    public int WarrantyDueCount { get; set; }
    public int LowStockCount { get; set; }
}

public class CustomerOption
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

public class ObjectRow
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = "";
    public string Name { get; set; } = "";
    public string Address { get; set; } = "";
    public string ContactPerson { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Notes { get; set; } = "";
}

public class EquipmentRow
{
    public int Id { get; set; }
    public int ObjectId { get; set; }
    public string ObjectName { get; set; } = "";
    public string Name { get; set; } = "";
    public string EquipmentType { get; set; } = "";
    public string Manufacturer { get; set; } = "";
    public string Model { get; set; } = "";
    public string SerialNumber { get; set; } = "";
    public DateTime? InstallationDate { get; set; }
    public DateTime? WarrantyUntil { get; set; }
    public DateTime? LastServiceDate { get; set; }
    public DateTime? NextServiceDate { get; set; }
    public string Status { get; set; } = "В эксплуатации";
    public string Notes { get; set; } = "";
}

public class EmployeeOption
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
}

public class RequestRow
{
    public int Id { get; set; }
    public int ObjectId { get; set; }
    public string ObjectName { get; set; } = "";
    public int? EquipmentId { get; set; }
    public string EquipmentName { get; set; } = "";
    public string RequestType { get; set; } = "Монтаж";
    public string Description { get; set; } = "";
    public string Priority { get; set; } = "Обычный";
    public string Status { get; set; } = "Новая";
    public int? AssignedTo { get; set; }
    public string AssignedName { get; set; } = "Не назначен";
    public DateTime CreatedAt { get; set; }
    public DateTime? PlannedDate { get; set; }
    public string Result { get; set; } = "";
}

public class MaintenanceRow
{
    public int Id { get; set; }
    public int EquipmentId { get; set; }
    public string EquipmentName { get; set; } = "";
    public string ObjectName { get; set; } = "";
    public int? AssignedTo { get; set; }
    public string AssignedName { get; set; } = "Не назначен";
    public DateTime ServiceDate { get; set; }
    public string ServiceType { get; set; } = "Плановое ТО";
    public string Status { get; set; } = "Запланировано";
    public string Comments { get; set; } = "";
}

public class MaterialRow
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Unit { get; set; } = "шт.";
    public decimal CurrentStock { get; set; }
    public decimal MinStock { get; set; }
    public string Notes { get; set; } = "";
}

public class AuditRow
{
    public DateTime CreatedAt { get; set; }
    public string Username { get; set; } = "";
    public string Action { get; set; } = "";
    public string EntityName { get; set; } = "";
    public string Details { get; set; } = "";
}

public class EmployeeRow
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
    public string Position { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Email { get; set; } = "";
}

public class CustomerRow
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Inn { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Email { get; set; } = "";
    public string Address { get; set; } = "";
}

public class MaintenanceActRow
{
    public int Id { get; set; }
    public DateTime ServiceDate { get; set; }
    public string CustomerName { get; set; } = "";
    public string ObjectName { get; set; } = "";
    public string ObjectAddress { get; set; } = "";
    public string EquipmentName { get; set; } = "";
    public string EquipmentType { get; set; } = "";
    public string Manufacturer { get; set; } = "";
    public string Model { get; set; } = "";
    public string SerialNumber { get; set; } = "";
    public string AssignedName { get; set; } = "Не назначен";
    public string ServiceType { get; set; } = "";
    public string Status { get; set; } = "";
    public string Comments { get; set; } = "";
}

public class EquipmentImportItem
{
    public EquipmentRow Equipment { get; set; } = new EquipmentRow();
    public int RowNumber { get; set; }
    public bool HasManufacturerColumn { get; set; }
    public bool HasModelColumn { get; set; }
    public bool HasSerialNumberColumn { get; set; }
    public bool HasInstallationDateColumn { get; set; }
    public bool HasWarrantyUntilColumn { get; set; }
    public bool HasLastServiceDateColumn { get; set; }
    public bool HasNextServiceDateColumn { get; set; }
    public bool HasStatusColumn { get; set; }
    public bool HasNotesColumn { get; set; }
}
}

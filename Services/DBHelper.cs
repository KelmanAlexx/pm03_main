using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Npgsql;
using VentilationService.Models;

namespace VentilationService.Services
{
    public static class DBHelper
    {
        public static string connectionString = "";

        public static async Task<DashboardStats> GetDashboardStatsAsync()
        {
            DashboardStats result = new DashboardStats();
            string sqlQuery = @"
                SELECT
                    (SELECT COUNT(*) FROM equipment) AS equipment_count,
                    (SELECT COUNT(*) FROM service_objects) AS objects_count,
                    (SELECT COUNT(*) FROM service_requests WHERE status NOT IN ('Выполнена', 'Отменена')) AS open_requests,
                    (SELECT COUNT(*) FROM equipment WHERE next_service_date BETWEEN CURRENT_DATE AND CURRENT_DATE + 30) AS maintenance_due,
                    (SELECT COUNT(*) FROM equipment WHERE warranty_until BETWEEN CURRENT_DATE AND CURRENT_DATE + 30) AS warranty_due,
                    (SELECT COUNT(*) FROM stock_items WHERE current_stock <= min_stock) AS low_stock;";

            using (var conn = new NpgsqlConnection(connectionString))
            {
                await conn.OpenAsync();
                using (var cmd = new NpgsqlCommand(sqlQuery, conn))
                {
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        if (await reader.ReadAsync())
                        {
                            result.EquipmentCount = Convert.ToInt32(reader["equipment_count"]);
                            result.ObjectsCount = Convert.ToInt32(reader["objects_count"]);
                            result.OpenRequestsCount = Convert.ToInt32(reader["open_requests"]);
                            result.MaintenanceDueCount = Convert.ToInt32(reader["maintenance_due"]);
                            result.WarrantyDueCount = Convert.ToInt32(reader["warranty_due"]);
                            result.LowStockCount = Convert.ToInt32(reader["low_stock"]);
                        }
                    }
                }
            }
            return result;
        }

        public static async Task<List<CustomerOption>> GetCustomersAsync()
        {
            List<CustomerOption> result = new List<CustomerOption>();
            string sqlQuery = "SELECT id, name FROM customers ORDER BY name;";

            using (var conn = new NpgsqlConnection(connectionString))
            {
                await conn.OpenAsync();
                using (var cmd = new NpgsqlCommand(sqlQuery, conn))
                {
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            CustomerOption item = new CustomerOption();
                            item.Id = Convert.ToInt32(reader["id"]);
                            item.Name = reader["name"].ToString() ?? "";
                            result.Add(item);
                        }
                    }
                }
            }
            return result;
        }

        public static async Task<List<CustomerRow>> GetCustomerDetailsAsync()
        {
            List<CustomerRow> result = new List<CustomerRow>();
            string sqlQuery = @"SELECT id, name, COALESCE(inn,''), COALESCE(phone,''),
                COALESCE(email,''), COALESCE(address,'') FROM customers ORDER BY name;";

            using (var conn = new NpgsqlConnection(connectionString))
            {
                await conn.OpenAsync();
                using (var cmd = new NpgsqlCommand(sqlQuery, conn))
                {
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            CustomerRow item = new CustomerRow();
                            item.Id = Convert.ToInt32(reader[0]);
                            item.Name = reader[1].ToString() ?? "";
                            item.Inn = reader[2].ToString() ?? "";
                            item.Phone = reader[3].ToString() ?? "";
                            item.Email = reader[4].ToString() ?? "";
                            item.Address = reader[5].ToString() ?? "";
                            result.Add(item);
                        }
                    }
                }
            }
            return result;
        }

        public static async Task SaveCustomerAsync(CustomerRow model, string username)
        {
            string sqlQuery;
            if (model.Id == 0)
            {
                sqlQuery = @"INSERT INTO customers (name, inn, phone, email, address)
                    VALUES (@name, @inn, @phone, @email, @address);";
            }
            else
            {
                sqlQuery = @"UPDATE customers SET name=@name, inn=@inn, phone=@phone,
                    email=@email, address=@address WHERE id=@id;";
            }

            using (var conn = new NpgsqlConnection(connectionString))
            {
                await conn.OpenAsync();
                using (var cmd = new NpgsqlCommand(sqlQuery, conn))
                {
                    cmd.Parameters.AddWithValue("name", model.Name.Trim());
                    cmd.Parameters.AddWithValue("inn", DbText(model.Inn));
                    cmd.Parameters.AddWithValue("phone", DbText(model.Phone));
                    cmd.Parameters.AddWithValue("email", DbText(model.Email));
                    cmd.Parameters.AddWithValue("address", DbText(model.Address));
                    if (model.Id != 0)
                    {
                        cmd.Parameters.AddWithValue("id", model.Id);
                    }
                    await cmd.ExecuteNonQueryAsync();
                }
            }
            await WriteAuditAsync(username, model.Id == 0 ? "Создание" : "Изменение", "Клиенты", model.Name);
        }

        public static async Task<List<ObjectRow>> GetObjectsAsync(string search = "")
        {
            List<ObjectRow> result = new List<ObjectRow>();
            string sqlQuery = @"
                SELECT o.id, o.customer_id, c.name, o.name, o.address,
                    COALESCE(o.contact_person, ''), COALESCE(o.phone, ''), COALESCE(o.notes, '')
                FROM service_objects o
                INNER JOIN customers c ON c.id = o.customer_id
                WHERE @search = '' OR o.name ILIKE @pattern OR o.address ILIKE @pattern OR c.name ILIKE @pattern
                ORDER BY o.name;";

            using (var conn = new NpgsqlConnection(connectionString))
            {
                await conn.OpenAsync();
                using (var cmd = new NpgsqlCommand(sqlQuery, conn))
                {
                    cmd.Parameters.AddWithValue("search", search.Trim());
                    cmd.Parameters.AddWithValue("pattern", "%" + search.Trim() + "%");
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            ObjectRow item = new ObjectRow();
                            item.Id = Convert.ToInt32(reader[0]);
                            item.CustomerId = Convert.ToInt32(reader[1]);
                            item.CustomerName = reader[2].ToString() ?? "";
                            item.Name = reader[3].ToString() ?? "";
                            item.Address = reader[4].ToString() ?? "";
                            item.ContactPerson = reader[5].ToString() ?? "";
                            item.Phone = reader[6].ToString() ?? "";
                            item.Notes = reader[7].ToString() ?? "";
                            result.Add(item);
                        }
                    }
                }
            }
            return result;
        }

        public static async Task SaveObjectAsync(ObjectRow model, string username)
        {
            string sqlQuery;
            if (model.Id == 0)
            {
                sqlQuery = @"INSERT INTO service_objects (customer_id, name, address, contact_person, phone, notes)
                    VALUES (@customer_id, @name, @address, @contact_person, @phone, @notes);";
            }
            else
            {
                sqlQuery = @"UPDATE service_objects SET customer_id=@customer_id, name=@name,
                    address=@address, contact_person=@contact_person, phone=@phone, notes=@notes,
                    updated_at=now() WHERE id=@id;";
            }

            using (var conn = new NpgsqlConnection(connectionString))
            {
                await conn.OpenAsync();
                using (var cmd = new NpgsqlCommand(sqlQuery, conn))
                {
                    cmd.Parameters.AddWithValue("customer_id", model.CustomerId);
                    cmd.Parameters.AddWithValue("name", model.Name.Trim());
                    cmd.Parameters.AddWithValue("address", model.Address.Trim());
                    cmd.Parameters.AddWithValue("contact_person", DbText(model.ContactPerson));
                    cmd.Parameters.AddWithValue("phone", DbText(model.Phone));
                    cmd.Parameters.AddWithValue("notes", DbText(model.Notes));
                    if (model.Id != 0)
                    {
                        cmd.Parameters.AddWithValue("id", model.Id);
                    }
                    await cmd.ExecuteNonQueryAsync();
                }
            }
            await WriteAuditAsync(username, model.Id == 0 ? "Создание" : "Изменение", "Объекты", model.Name);
        }

        public static async Task<List<EquipmentRow>> GetEquipmentAsync(string search = "", bool dueOnly = false)
        {
            List<EquipmentRow> result = new List<EquipmentRow>();
            string sqlQuery = @"
                SELECT e.id, e.object_id, o.name, e.name, e.equipment_type, COALESCE(e.manufacturer,''),
                    COALESCE(e.model,''), COALESCE(e.serial_number,''), e.installation_date, e.warranty_until,
                    e.last_service_date, e.next_service_date, e.status, COALESCE(e.notes,'')
                FROM equipment e
                INNER JOIN service_objects o ON o.id = e.object_id
                WHERE (@search = '' OR e.name ILIKE @pattern OR e.serial_number ILIKE @pattern
                    OR e.manufacturer ILIKE @pattern OR o.name ILIKE @pattern)
                    AND (NOT @due_only OR
                        (e.next_service_date IS NOT NULL AND e.next_service_date <= CURRENT_DATE + 30) OR
                        (e.warranty_until IS NOT NULL AND e.warranty_until <= CURRENT_DATE + 30))
                ORDER BY e.next_service_date NULLS LAST, e.name;";

            using (var conn = new NpgsqlConnection(connectionString))
            {
                await conn.OpenAsync();
                using (var cmd = new NpgsqlCommand(sqlQuery, conn))
                {
                    cmd.Parameters.AddWithValue("search", search.Trim());
                    cmd.Parameters.AddWithValue("pattern", "%" + search.Trim() + "%");
                    cmd.Parameters.AddWithValue("due_only", dueOnly);
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            EquipmentRow item = new EquipmentRow();
                            item.Id = Convert.ToInt32(reader[0]);
                            item.ObjectId = Convert.ToInt32(reader[1]);
                            item.ObjectName = reader[2].ToString() ?? "";
                            item.Name = reader[3].ToString() ?? "";
                            item.EquipmentType = reader[4].ToString() ?? "";
                            item.Manufacturer = reader[5].ToString() ?? "";
                            item.Model = reader[6].ToString() ?? "";
                            item.SerialNumber = reader[7].ToString() ?? "";
                            item.InstallationDate = NullableDate(reader, 8);
                            item.WarrantyUntil = NullableDate(reader, 9);
                            item.LastServiceDate = NullableDate(reader, 10);
                            item.NextServiceDate = NullableDate(reader, 11);
                            item.Status = reader[12].ToString() ?? "";
                            item.Notes = reader[13].ToString() ?? "";
                            result.Add(item);
                        }
                    }
                }
            }
            return result;
        }

        public static async Task SaveEquipmentAsync(EquipmentRow model, string username)
        {
            string sqlQuery;
            if (model.Id == 0)
            {
                sqlQuery = @"INSERT INTO equipment (object_id, name, equipment_type, manufacturer, model, serial_number,
                    installation_date, warranty_until, last_service_date, next_service_date, status, notes)
                    VALUES (@object_id, @name, @type, @manufacturer, @model, @serial, @installation,
                    @warranty, @last_service, @next_service, @status, @notes);";
            }
            else
            {
                sqlQuery = @"UPDATE equipment SET object_id=@object_id, name=@name, equipment_type=@type,
                    manufacturer=@manufacturer, model=@model, serial_number=@serial,
                    installation_date=@installation, warranty_until=@warranty,
                    last_service_date=@last_service, next_service_date=@next_service,
                    status=@status, notes=@notes, updated_at=now() WHERE id=@id;";
            }

            using (var conn = new NpgsqlConnection(connectionString))
            {
                await conn.OpenAsync();
                using (var cmd = new NpgsqlCommand(sqlQuery, conn))
                {
                    cmd.Parameters.AddWithValue("object_id", model.ObjectId);
                    cmd.Parameters.AddWithValue("name", model.Name.Trim());
                    cmd.Parameters.AddWithValue("type", model.EquipmentType.Trim());
                    cmd.Parameters.AddWithValue("manufacturer", DbText(model.Manufacturer));
                    cmd.Parameters.AddWithValue("model", DbText(model.Model));
                    cmd.Parameters.AddWithValue("serial", DbText(model.SerialNumber));
                    cmd.Parameters.AddWithValue("installation", DbDate(model.InstallationDate));
                    cmd.Parameters.AddWithValue("warranty", DbDate(model.WarrantyUntil));
                    cmd.Parameters.AddWithValue("last_service", DbDate(model.LastServiceDate));
                    cmd.Parameters.AddWithValue("next_service", DbDate(model.NextServiceDate));
                    cmd.Parameters.AddWithValue("status", model.Status);
                    cmd.Parameters.AddWithValue("notes", DbText(model.Notes));
                    if (model.Id != 0)
                    {
                        cmd.Parameters.AddWithValue("id", model.Id);
                    }
                    await cmd.ExecuteNonQueryAsync();
                }
            }
            await WriteAuditAsync(username, model.Id == 0 ? "Создание" : "Изменение", "Оборудование", model.Name);
        }

        public static async Task<(int Added, int Updated, List<string> Errors)> ImportEquipmentAsync(
            List<EquipmentImportItem> rows, string username)
        {
            int added = 0;
            int updated = 0;
            List<string> errors = new List<string>();

            const string updateSql = @"UPDATE equipment SET
                object_id=@object_id,
                name=@name,
                equipment_type=@type,
                manufacturer=CASE WHEN @has_manufacturer THEN @manufacturer ELSE manufacturer END,
                model=CASE WHEN @has_model THEN @model ELSE model END,
                serial_number=CASE WHEN @has_serial THEN @serial ELSE serial_number END,
                installation_date=CASE WHEN @has_installation THEN @installation ELSE installation_date END,
                warranty_until=CASE WHEN @has_warranty THEN @warranty ELSE warranty_until END,
                last_service_date=CASE WHEN @has_last_service THEN @last_service ELSE last_service_date END,
                next_service_date=CASE WHEN @has_next_service THEN @next_service ELSE next_service_date END,
                status=CASE WHEN @has_status THEN @status ELSE status END,
                notes=CASE WHEN @has_notes THEN @notes ELSE notes END,
                updated_at=now()
                WHERE id=@id;";

            const string insertSql = @"INSERT INTO equipment (object_id, name, equipment_type, manufacturer, model,
                serial_number, installation_date, warranty_until, last_service_date, next_service_date, status, notes)
                VALUES (@object_id, @name, @type, @manufacturer, @model, @serial, @installation,
                @warranty, @last_service, @next_service, @status, @notes);";

            using (var conn = new NpgsqlConnection(connectionString))
            {
                await conn.OpenAsync();

                foreach (EquipmentImportItem importItem in rows)
                {
                    try
                    {
                        int affected = 0;
                        if (importItem.Equipment.Id > 0)
                        {
                            using (var updateCommand = new NpgsqlCommand(updateSql, conn))
                            {
                                AddEquipmentImportParameters(updateCommand, importItem, true);
                                updateCommand.Parameters.AddWithValue("id", importItem.Equipment.Id);
                                affected = await updateCommand.ExecuteNonQueryAsync();
                            }
                        }

                        if (affected > 0)
                        {
                            updated++;
                        }
                        else
                        {
                            using (var insertCommand = new NpgsqlCommand(insertSql, conn))
                            {
                                AddEquipmentImportParameters(insertCommand, importItem, false);
                                await insertCommand.ExecuteNonQueryAsync();
                            }
                            added++;
                        }
                    }
                    catch (Exception ex)
                    {
                        errors.Add("Строка " + importItem.RowNumber + ": " + ex.Message);
                    }
                }
            }

            if (added > 0 || updated > 0)
            {
                await WriteAuditAsync(username, "Импорт CSV", "Оборудование",
                    "Добавлено: " + added + ", обновлено: " + updated + ", ошибок: " + errors.Count);
            }

            return (added, updated, errors);
        }

        private static void AddEquipmentImportParameters(NpgsqlCommand cmd, EquipmentImportItem importItem, bool includeColumnFlags)
        {
            EquipmentRow model = importItem.Equipment;
            cmd.Parameters.AddWithValue("object_id", model.ObjectId);
            cmd.Parameters.AddWithValue("name", model.Name.Trim());
            cmd.Parameters.AddWithValue("type", model.EquipmentType.Trim());
            cmd.Parameters.AddWithValue("manufacturer", DbText(model.Manufacturer));
            cmd.Parameters.AddWithValue("model", DbText(model.Model));
            cmd.Parameters.AddWithValue("serial", DbText(model.SerialNumber));
            cmd.Parameters.AddWithValue("installation", DbDate(model.InstallationDate));
            cmd.Parameters.AddWithValue("warranty", DbDate(model.WarrantyUntil));
            cmd.Parameters.AddWithValue("last_service", DbDate(model.LastServiceDate));
            cmd.Parameters.AddWithValue("next_service", DbDate(model.NextServiceDate));
            cmd.Parameters.AddWithValue("status", model.Status);
            cmd.Parameters.AddWithValue("notes", DbText(model.Notes));
            if (includeColumnFlags)
            {
                cmd.Parameters.AddWithValue("has_manufacturer", importItem.HasManufacturerColumn);
                cmd.Parameters.AddWithValue("has_model", importItem.HasModelColumn);
                cmd.Parameters.AddWithValue("has_serial", importItem.HasSerialNumberColumn);
                cmd.Parameters.AddWithValue("has_installation", importItem.HasInstallationDateColumn);
                cmd.Parameters.AddWithValue("has_warranty", importItem.HasWarrantyUntilColumn);
                cmd.Parameters.AddWithValue("has_last_service", importItem.HasLastServiceDateColumn);
                cmd.Parameters.AddWithValue("has_next_service", importItem.HasNextServiceDateColumn);
                cmd.Parameters.AddWithValue("has_status", importItem.HasStatusColumn);
                cmd.Parameters.AddWithValue("has_notes", importItem.HasNotesColumn);
            }
        }

        public static async Task<List<EmployeeRow>> GetEmployeeDetailsAsync()
        {
            List<EmployeeRow> result = new List<EmployeeRow>();
            string sqlQuery = @"SELECT id, full_name, position, COALESCE(phone,''), COALESCE(email,'')
                FROM employees WHERE is_active=TRUE ORDER BY full_name;";

            using (var conn = new NpgsqlConnection(connectionString))
            {
                await conn.OpenAsync();
                using (var cmd = new NpgsqlCommand(sqlQuery, conn))
                {
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            EmployeeRow item = new EmployeeRow();
                            item.Id = Convert.ToInt32(reader[0]);
                            item.FullName = reader[1].ToString() ?? "";
                            item.Position = reader[2].ToString() ?? "";
                            item.Phone = reader[3].ToString() ?? "";
                            item.Email = reader[4].ToString() ?? "";
                            result.Add(item);
                        }
                    }
                }
            }
            return result;
        }

        public static async Task<List<EmployeeOption>> GetEmployeesAsync()
        {
            List<EmployeeOption> result = new List<EmployeeOption>();
            string sqlQuery = "SELECT id, full_name FROM employees WHERE is_active=TRUE ORDER BY full_name;";

            using (var conn = new NpgsqlConnection(connectionString))
            {
                await conn.OpenAsync();
                using (var cmd = new NpgsqlCommand(sqlQuery, conn))
                {
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            EmployeeOption item = new EmployeeOption();
                            item.Id = Convert.ToInt32(reader[0]);
                            item.FullName = reader[1].ToString() ?? "";
                            result.Add(item);
                        }
                    }
                }
            }
            return result;
        }

        public static async Task<List<RequestRow>> GetRequestsAsync(string search = "")
        {
            List<RequestRow> result = new List<RequestRow>();
            string sqlQuery = @"
                SELECT r.id, r.object_id, o.name, r.equipment_id, COALESCE(e.name,''), r.request_type,
                    r.description, r.priority, r.status, r.assigned_to, COALESCE(emp.full_name,'Не назначен'),
                    r.created_at, r.planned_date, COALESCE(r.result,'')
                FROM service_requests r
                INNER JOIN service_objects o ON o.id = r.object_id
                LEFT JOIN equipment e ON e.id = r.equipment_id
                LEFT JOIN employees emp ON emp.id = r.assigned_to
                WHERE @search = '' OR o.name ILIKE @pattern OR r.description ILIKE @pattern OR r.request_type ILIKE @pattern
                ORDER BY r.created_at DESC;";

            using (var conn = new NpgsqlConnection(connectionString))
            {
                await conn.OpenAsync();
                using (var cmd = new NpgsqlCommand(sqlQuery, conn))
                {
                    cmd.Parameters.AddWithValue("search", search.Trim());
                    cmd.Parameters.AddWithValue("pattern", "%" + search.Trim() + "%");
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            RequestRow item = new RequestRow();
                            item.Id = Convert.ToInt32(reader[0]);
                            item.ObjectId = Convert.ToInt32(reader[1]);
                            item.ObjectName = reader[2].ToString() ?? "";
                            item.EquipmentId = reader.IsDBNull(3) ? (int?)null : Convert.ToInt32(reader[3]);
                            item.EquipmentName = reader[4].ToString() ?? "";
                            item.RequestType = reader[5].ToString() ?? "";
                            item.Description = reader[6].ToString() ?? "";
                            item.Priority = reader[7].ToString() ?? "";
                            item.Status = reader[8].ToString() ?? "";
                            item.AssignedTo = reader.IsDBNull(9) ? (int?)null : Convert.ToInt32(reader[9]);
                            item.AssignedName = reader[10].ToString() ?? "Не назначен";
                            item.CreatedAt = Convert.ToDateTime(reader[11]);
                            item.PlannedDate = NullableDate(reader, 12);
                            item.Result = reader[13].ToString() ?? "";
                            result.Add(item);
                        }
                    }
                }
            }
            return result;
        }

        public static async Task SaveRequestAsync(RequestRow model, string username)
        {
            string sqlQuery;
            if (model.Id == 0)
            {
                sqlQuery = @"INSERT INTO service_requests (object_id, equipment_id, request_type, description,
                    priority, status, assigned_to, planned_date, result)
                    VALUES (@object_id, @equipment_id, @type, @description, @priority, @status, @assigned_to, @planned, @result);";
            }
            else
            {
                sqlQuery = @"UPDATE service_requests SET object_id=@object_id, equipment_id=@equipment_id,
                    request_type=@type, description=@description, priority=@priority, status=@status,
                    assigned_to=@assigned_to, planned_date=@planned, result=@result, updated_at=now()
                    WHERE id=@id;";
            }

            using (var conn = new NpgsqlConnection(connectionString))
            {
                await conn.OpenAsync();
                using (var cmd = new NpgsqlCommand(sqlQuery, conn))
                {
                    cmd.Parameters.AddWithValue("object_id", model.ObjectId);
                    cmd.Parameters.AddWithValue("equipment_id", DbNullableInt(model.EquipmentId));
                    cmd.Parameters.AddWithValue("type", model.RequestType);
                    cmd.Parameters.AddWithValue("description", model.Description.Trim());
                    cmd.Parameters.AddWithValue("priority", model.Priority);
                    cmd.Parameters.AddWithValue("status", model.Status);
                    cmd.Parameters.AddWithValue("assigned_to", DbNullableInt(model.AssignedTo));
                    cmd.Parameters.AddWithValue("planned", DbDate(model.PlannedDate));
                    cmd.Parameters.AddWithValue("result", DbText(model.Result));
                    if (model.Id != 0)
                    {
                        cmd.Parameters.AddWithValue("id", model.Id);
                    }
                    await cmd.ExecuteNonQueryAsync();
                }
            }
            await WriteAuditAsync(username, model.Id == 0 ? "Создание" : "Изменение", "Заявки", "Заявка №" + model.Id + ": " + model.RequestType);
        }

        public static async Task<List<MaintenanceRow>> GetMaintenanceAsync()
        {
            List<MaintenanceRow> result = new List<MaintenanceRow>();
            string sqlQuery = @"
                SELECT m.id, m.equipment_id, e.name, o.name, m.assigned_to,
                    COALESCE(emp.full_name,'Не назначен'), m.service_date, m.service_type, m.status, COALESCE(m.comments,'')
                FROM maintenance_schedule m
                INNER JOIN equipment e ON e.id=m.equipment_id
                INNER JOIN service_objects o ON o.id=e.object_id
                LEFT JOIN employees emp ON emp.id=m.assigned_to
                ORDER BY m.service_date, m.id;";

            using (var conn = new NpgsqlConnection(connectionString))
            {
                await conn.OpenAsync();
                using (var cmd = new NpgsqlCommand(sqlQuery, conn))
                {
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            MaintenanceRow item = new MaintenanceRow();
                            item.Id = Convert.ToInt32(reader[0]);
                            item.EquipmentId = Convert.ToInt32(reader[1]);
                            item.EquipmentName = reader[2].ToString() ?? "";
                            item.ObjectName = reader[3].ToString() ?? "";
                            item.AssignedTo = reader.IsDBNull(4) ? (int?)null : Convert.ToInt32(reader[4]);
                            item.AssignedName = reader[5].ToString() ?? "Не назначен";
                            item.ServiceDate = reader.GetFieldValue<DateOnly>(6).ToDateTime(TimeOnly.MinValue);
                            item.ServiceType = reader[7].ToString() ?? "";
                            item.Status = reader[8].ToString() ?? "";
                            item.Comments = reader[9].ToString() ?? "";
                            result.Add(item);
                        }
                    }
                }
            }
            return result;
        }

        public static async Task<MaintenanceActRow?> GetMaintenanceActAsync(int id)
        {
            MaintenanceActRow? result = null;
            string sqlQuery = @"
                SELECT m.id, m.service_date, c.name, o.name, o.address, e.name, e.equipment_type,
                    COALESCE(e.manufacturer,''), COALESCE(e.model,''), COALESCE(e.serial_number,''),
                    COALESCE(emp.full_name,'Не назначен'), m.service_type, m.status, COALESCE(m.comments,'')
                FROM maintenance_schedule m
                INNER JOIN equipment e ON e.id=m.equipment_id
                INNER JOIN service_objects o ON o.id=e.object_id
                INNER JOIN customers c ON c.id=o.customer_id
                LEFT JOIN employees emp ON emp.id=m.assigned_to
                WHERE m.id=@id;";

            using (var conn = new NpgsqlConnection(connectionString))
            {
                await conn.OpenAsync();
                using (var cmd = new NpgsqlCommand(sqlQuery, conn))
                {
                    cmd.Parameters.AddWithValue("id", id);
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        if (await reader.ReadAsync())
                        {
                            result = new MaintenanceActRow();
                            result.Id = Convert.ToInt32(reader[0]);
                            result.ServiceDate = reader.GetFieldValue<DateOnly>(1).ToDateTime(TimeOnly.MinValue);
                            result.CustomerName = reader[2].ToString() ?? "";
                            result.ObjectName = reader[3].ToString() ?? "";
                            result.ObjectAddress = reader[4].ToString() ?? "";
                            result.EquipmentName = reader[5].ToString() ?? "";
                            result.EquipmentType = reader[6].ToString() ?? "";
                            result.Manufacturer = reader[7].ToString() ?? "";
                            result.Model = reader[8].ToString() ?? "";
                            result.SerialNumber = reader[9].ToString() ?? "";
                            result.AssignedName = reader[10].ToString() ?? "Не назначен";
                            result.ServiceType = reader[11].ToString() ?? "";
                            result.Status = reader[12].ToString() ?? "";
                            result.Comments = reader[13].ToString() ?? "";
                        }
                    }
                }
            }
            return result;
        }

        public static async Task SaveMaintenanceAsync(MaintenanceRow model, string username)
        {
            string sqlQuery;
            if (model.Id == 0)
            {
                sqlQuery = @"INSERT INTO maintenance_schedule (equipment_id, assigned_to, service_date, service_type, status, comments)
                    VALUES (@equipment_id, @assigned_to, @service_date, @service_type, @status, @comments);";
            }
            else
            {
                sqlQuery = @"UPDATE maintenance_schedule SET equipment_id=@equipment_id, assigned_to=@assigned_to,
                    service_date=@service_date, service_type=@service_type, status=@status, comments=@comments
                    WHERE id=@id;";
            }

            using (var conn = new NpgsqlConnection(connectionString))
            {
                await conn.OpenAsync();
                using (var cmd = new NpgsqlCommand(sqlQuery, conn))
                {
                    cmd.Parameters.AddWithValue("equipment_id", model.EquipmentId);
                    cmd.Parameters.AddWithValue("assigned_to", DbNullableInt(model.AssignedTo));
                    cmd.Parameters.AddWithValue("service_date", model.ServiceDate.Date);
                    cmd.Parameters.AddWithValue("service_type", model.ServiceType);
                    cmd.Parameters.AddWithValue("status", model.Status);
                    cmd.Parameters.AddWithValue("comments", DbText(model.Comments));
                    if (model.Id != 0)
                    {
                        cmd.Parameters.AddWithValue("id", model.Id);
                    }
                    await cmd.ExecuteNonQueryAsync();
                }
            }
            await WriteAuditAsync(username, model.Id == 0 ? "Создание" : "Изменение", "График обслуживания", model.EquipmentName);
        }

        public static async Task<List<MaterialRow>> GetMaterialsAsync()
        {
            List<MaterialRow> result = new List<MaterialRow>();
            string sqlQuery = "SELECT id, name, unit, current_stock, min_stock, COALESCE(notes,'') FROM stock_items ORDER BY name;";

            using (var conn = new NpgsqlConnection(connectionString))
            {
                await conn.OpenAsync();
                using (var cmd = new NpgsqlCommand(sqlQuery, conn))
                {
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            MaterialRow item = new MaterialRow();
                            item.Id = Convert.ToInt32(reader[0]);
                            item.Name = reader[1].ToString() ?? "";
                            item.Unit = reader[2].ToString() ?? "";
                            item.CurrentStock = Convert.ToDecimal(reader[3]);
                            item.MinStock = Convert.ToDecimal(reader[4]);
                            item.Notes = reader[5].ToString() ?? "";
                            result.Add(item);
                        }
                    }
                }
            }
            return result;
        }

        public static async Task UpdateMaterialStockAsync(int id, decimal quantity, string username)
        {
            string sqlQuery = "UPDATE stock_items SET current_stock=@quantity, updated_at=now() WHERE id=@id;";
            using (var conn = new NpgsqlConnection(connectionString))
            {
                await conn.OpenAsync();
                using (var cmd = new NpgsqlCommand(sqlQuery, conn))
                {
                    cmd.Parameters.AddWithValue("quantity", quantity);
                    cmd.Parameters.AddWithValue("id", id);
                    await cmd.ExecuteNonQueryAsync();
                }
            }
            await WriteAuditAsync(username, "Изменение остатка", "Расходные материалы", "Позиция №" + id + ", остаток: " + quantity);
        }

        public static async Task<List<AuditRow>> GetAuditLogsAsync(int limit = 100)
        {
            List<AuditRow> result = new List<AuditRow>();
            string sqlQuery = @"SELECT created_at, username, action, entity_name, details
                FROM audit_logs ORDER BY created_at DESC LIMIT @limit;";

            using (var conn = new NpgsqlConnection(connectionString))
            {
                await conn.OpenAsync();
                using (var cmd = new NpgsqlCommand(sqlQuery, conn))
                {
                    cmd.Parameters.AddWithValue("limit", limit);
                    using (var reader = await cmd.ExecuteReaderAsync())
                    {
                        while (await reader.ReadAsync())
                        {
                            AuditRow item = new AuditRow();
                            item.CreatedAt = Convert.ToDateTime(reader[0]);
                            item.Username = reader[1].ToString() ?? "";
                            item.Action = reader[2].ToString() ?? "";
                            item.EntityName = reader[3].ToString() ?? "";
                            item.Details = reader[4].ToString() ?? "";
                            result.Add(item);
                        }
                    }
                }
            }
            return result;
        }

        public static async Task WriteAuditAsync(string username, string action, string entityName, string details)
        {
            string sqlQuery = @"INSERT INTO audit_logs (username, action, entity_name, details)
                VALUES (@username, @action, @entity, @details);";

            using (var conn = new NpgsqlConnection(connectionString))
            {
                await conn.OpenAsync();
                using (var cmd = new NpgsqlCommand(sqlQuery, conn))
                {
                    cmd.Parameters.AddWithValue("username", username);
                    cmd.Parameters.AddWithValue("action", action);
                    cmd.Parameters.AddWithValue("entity", entityName);
                    cmd.Parameters.AddWithValue("details", details);
                    await cmd.ExecuteNonQueryAsync();
                }
            }
        }

        private static object DbText(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return DBNull.Value;
            }
            return value.Trim();
        }

        private static object DbDate(DateTime? value)
        {
            if (value.HasValue)
            {
                return value.Value.Date;
            }
            return DBNull.Value;
        }

        private static object DbNullableInt(int? value)
        {
            if (value.HasValue)
            {
                return value.Value;
            }
            return DBNull.Value;
        }

        private static DateTime? NullableDate(NpgsqlDataReader reader, int ordinal)
        {
            if (reader.IsDBNull(ordinal))
            {
                return null;
            }
            return reader.GetDateTime(ordinal);
        }
    }
}

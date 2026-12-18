using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using VentilationService.Models;

namespace VentilationService.Services
{
    public class EquipmentCsvParseResult
    {
        public List<EquipmentImportItem> Items { get; } = new List<EquipmentImportItem>();
        public List<string> Errors { get; } = new List<string>();
        public int TotalRows { get; set; }
    }

    public static class EquipmentCsvService
    {
        private static readonly string[] AllowedStatuses =
        {
            "В эксплуатации", "На обслуживании", "Неисправно", "Списано"
        };

        public static EquipmentCsvParseResult Parse(string content, IList<ObjectRow> objects)
        {
            EquipmentCsvParseResult result = new EquipmentCsvParseResult();
            List<List<string>> records;

            try
            {
                records = ParseRecords(content);
            }
            catch (FormatException ex)
            {
                result.Errors.Add("Ошибка структуры CSV: " + ex.Message);
                return result;
            }

            int headerIndex = records.FindIndex(row => row.Any(value => !string.IsNullOrWhiteSpace(value)));
            if (headerIndex < 0)
            {
                result.Errors.Add("CSV-файл пустой.");
                return result;
            }

            List<string> headers = records[headerIndex].Select(NormalizeHeader).ToList();
            int idColumn = FindColumn(headers, "ID", "ID оборудования", "EquipmentId", "equipment_id");
            int objectIdColumn = FindColumn(headers, "ID объекта", "Объект ID", "ObjectId", "object_id");
            int objectNameColumn = FindColumn(headers, "Объект", "Название объекта", "Object", "ObjectName");
            int nameColumn = FindColumn(headers, "Оборудование", "Наименование", "Наименование оборудования", "Equipment");
            int typeColumn = FindColumn(headers, "Тип", "Тип оборудования", "EquipmentType");
            int manufacturerColumn = FindColumn(headers, "Производитель", "Manufacturer");
            int modelColumn = FindColumn(headers, "Модель", "Model");
            int serialColumn = FindColumn(headers, "Серийный номер", "SerialNumber", "serial_number");
            int installationColumn = FindColumn(headers, "Монтаж", "Дата монтажа", "InstallationDate", "installation_date");
            int warrantyColumn = FindColumn(headers, "Гарантия до", "WarrantyUntil", "warranty_until");
            int lastServiceColumn = FindColumn(headers, "Последнее ТО", "Последнее обслуживание", "LastServiceDate", "last_service_date");
            int nextServiceColumn = FindColumn(headers, "Следующее ТО", "Следующее обслуживание", "NextServiceDate", "next_service_date");
            int statusColumn = FindColumn(headers, "Статус", "Status");
            int notesColumn = FindColumn(headers, "Примечание", "Примечания", "Notes");

            if (objectIdColumn < 0 && objectNameColumn < 0)
            {
                result.Errors.Add("В заголовке CSV отсутствует столбец «Объект» или «ID объекта».");
            }
            if (nameColumn < 0)
            {
                result.Errors.Add("В заголовке CSV отсутствует обязательный столбец «Оборудование».");
            }
            if (typeColumn < 0)
            {
                result.Errors.Add("В заголовке CSV отсутствует обязательный столбец «Тип».");
            }
            if (result.Errors.Count > 0)
            {
                return result;
            }

            Dictionary<int, ObjectRow> objectsById = objects.ToDictionary(item => item.Id);
            Dictionary<string, List<ObjectRow>> objectsByName = objects
                .GroupBy(item => item.Name.Trim(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.OrdinalIgnoreCase);

            for (int recordIndex = headerIndex + 1; recordIndex < records.Count; recordIndex++)
            {
                List<string> row = records[recordIndex];
                if (row.All(value => string.IsNullOrWhiteSpace(value)))
                {
                    continue;
                }

                result.TotalRows++;
                int rowNumber = recordIndex + 1;

                try
                {
                    EquipmentRow equipment = new EquipmentRow();
                    string idText = GetValue(row, idColumn);
                    if (!string.IsNullOrWhiteSpace(idText))
                    {
                        if (!int.TryParse(idText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id) || id < 0)
                        {
                            throw new FormatException("неверный ID оборудования: " + idText);
                        }
                        equipment.Id = id;
                    }

                    string objectIdText = GetValue(row, objectIdColumn);
                    if (!string.IsNullOrWhiteSpace(objectIdText))
                    {
                        if (!int.TryParse(objectIdText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int objectId) || !objectsById.ContainsKey(objectId))
                        {
                            throw new FormatException("не найден объект с ID «" + objectIdText + "»");
                        }
                        equipment.ObjectId = objectId;
                        equipment.ObjectName = objectsById[objectId].Name;
                    }
                    else
                    {
                        string objectName = GetValue(row, objectNameColumn).Trim();
                        if (string.IsNullOrWhiteSpace(objectName))
                        {
                            throw new FormatException("не указано название объекта или его ID");
                        }
                        if (!objectsByName.TryGetValue(objectName, out List<ObjectRow>? matchingObjects))
                        {
                            throw new FormatException("объект «" + objectName + "» не найден");
                        }
                        if (matchingObjects.Count != 1)
                        {
                            throw new FormatException("название объекта «" + objectName + "» неоднозначно; укажите ID объекта");
                        }
                        equipment.ObjectId = matchingObjects[0].Id;
                        equipment.ObjectName = matchingObjects[0].Name;
                    }

                    equipment.Name = GetValue(row, nameColumn).Trim();
                    equipment.EquipmentType = GetValue(row, typeColumn).Trim();
                    if (string.IsNullOrWhiteSpace(equipment.Name))
                    {
                        throw new FormatException("не заполнено наименование оборудования");
                    }
                    if (string.IsNullOrWhiteSpace(equipment.EquipmentType))
                    {
                        throw new FormatException("не указан тип оборудования");
                    }

                    equipment.Manufacturer = GetValue(row, manufacturerColumn).Trim();
                    equipment.Model = GetValue(row, modelColumn).Trim();
                    equipment.SerialNumber = GetValue(row, serialColumn).Trim();
                    equipment.InstallationDate = ParseDate(GetValue(row, installationColumn), "Монтаж");
                    equipment.WarrantyUntil = ParseDate(GetValue(row, warrantyColumn), "Гарантия до");
                    equipment.LastServiceDate = ParseDate(GetValue(row, lastServiceColumn), "Последнее ТО");
                    equipment.NextServiceDate = ParseDate(GetValue(row, nextServiceColumn), "Следующее ТО");
                    equipment.Notes = GetValue(row, notesColumn).Trim();

                    string status = GetValue(row, statusColumn).Trim();
                    if (string.IsNullOrWhiteSpace(status))
                    {
                        equipment.Status = "В эксплуатации";
                    }
                    else
                    {
                        string? validStatus = AllowedStatuses.FirstOrDefault(value =>
                            string.Equals(value, status, StringComparison.OrdinalIgnoreCase));
                        if (validStatus == null)
                        {
                            throw new FormatException("недопустимый статус «" + status + "»");
                        }
                        equipment.Status = validStatus;
                    }

                    CheckLength(equipment.Name, 200, "Оборудование");
                    CheckLength(equipment.EquipmentType, 100, "Тип");
                    CheckLength(equipment.Manufacturer, 120, "Производитель");
                    CheckLength(equipment.Model, 120, "Модель");
                    CheckLength(equipment.SerialNumber, 120, "Серийный номер");
                    CheckLength(equipment.Status, 40, "Статус");

                    result.Items.Add(new EquipmentImportItem
                    {
                        Equipment = equipment,
                        RowNumber = rowNumber,
                        HasManufacturerColumn = manufacturerColumn >= 0,
                        HasModelColumn = modelColumn >= 0,
                        HasSerialNumberColumn = serialColumn >= 0,
                        HasInstallationDateColumn = installationColumn >= 0,
                        HasWarrantyUntilColumn = warrantyColumn >= 0,
                        HasLastServiceDateColumn = lastServiceColumn >= 0,
                        HasNextServiceDateColumn = nextServiceColumn >= 0,
                        HasStatusColumn = statusColumn >= 0,
                        HasNotesColumn = notesColumn >= 0
                    });
                }
                catch (FormatException ex)
                {
                    result.Errors.Add("Строка " + rowNumber + ": " + ex.Message + ".");
                }
            }

            return result;
        }

        private static List<List<string>> ParseRecords(string content)
        {
            List<List<string>> records = new List<List<string>>();
            List<string> currentRecord = new List<string>();
            StringBuilder field = new StringBuilder();
            bool insideQuotes = false;

            for (int i = 0; i < content.Length; i++)
            {
                char current = content[i];
                if (insideQuotes)
                {
                    if (current == '"')
                    {
                        if (i + 1 < content.Length && content[i + 1] == '"')
                        {
                            field.Append('"');
                            i++;
                        }
                        else
                        {
                            insideQuotes = false;
                        }
                    }
                    else
                    {
                        field.Append(current);
                    }
                }
                else if (current == '"' && field.Length == 0)
                {
                    insideQuotes = true;
                }
                else if (current == ';')
                {
                    currentRecord.Add(field.ToString());
                    field.Clear();
                }
                else if (current == '\r' || current == '\n')
                {
                    if (current == '\r' && i + 1 < content.Length && content[i + 1] == '\n')
                    {
                        i++;
                    }
                    currentRecord.Add(field.ToString());
                    field.Clear();
                    records.Add(currentRecord);
                    currentRecord = new List<string>();
                }
                else
                {
                    field.Append(current);
                }
            }

            if (insideQuotes)
            {
                throw new FormatException("в файле есть незакрытая кавычка.");
            }

            if (field.Length > 0 || currentRecord.Count > 0)
            {
                currentRecord.Add(field.ToString());
                records.Add(currentRecord);
            }

            return records;
        }

        private static int FindColumn(List<string> headers, params string[] aliases)
        {
            for (int i = 0; i < headers.Count; i++)
            {
                if (aliases.Any(alias => string.Equals(headers[i], NormalizeHeader(alias), StringComparison.OrdinalIgnoreCase)))
                {
                    return i;
                }
            }
            return -1;
        }

        private static string NormalizeHeader(string value)
        {
            return value.Trim().Trim('\uFEFF');
        }

        private static string GetValue(List<string> row, int column)
        {
            if (column < 0 || column >= row.Count)
            {
                return "";
            }
            return row[column];
        }

        private static DateTime? ParseDate(string value, string columnName)
        {
            value = value.Trim();
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            string[] formats =
            {
                "dd.MM.yyyy", "d.M.yyyy", "yyyy-MM-dd", "yyyy-MM-dd HH:mm:ss",
                "yyyy-MM-ddTHH:mm:ss", "dd/MM/yyyy", "d/M/yyyy"
            };

            if (DateTime.TryParseExact(value, formats, CultureInfo.InvariantCulture,
                DateTimeStyles.AllowWhiteSpaces, out DateTime parsed))
            {
                return parsed.Date;
            }

            if (DateTime.TryParse(value, CultureInfo.GetCultureInfo("ru-RU"), DateTimeStyles.AllowWhiteSpaces, out parsed))
            {
                return parsed.Date;
            }

            throw new FormatException("неверный формат даты в столбце «" + columnName + "»: " + value);
        }

        private static void CheckLength(string value, int maxLength, string columnName)
        {
            if (value.Length > maxLength)
            {
                throw new FormatException("значение в столбце «" + columnName + "» длиннее " + maxLength + " символов");
            }
        }
    }
}

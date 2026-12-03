using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Data.Sqlite;

namespace RepairRequestor.services
{
    /// <summary>
    /// Ошибка доступа к файлу базы данных (файл отсутствует или повреждён).
    /// </summary>
    internal sealed class DatabaseUnavailableException : Exception
    {
        public DatabaseUnavailableException(string message)
            : base(message)
        {
        }

        public DatabaseUnavailableException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }

    /// <summary>
    /// Нарушение бизнес-правила: действие недопустимо для текущей роли,
    /// владельца или статуса заявки.
    /// </summary>
    internal sealed class BusinessRuleException : Exception
    {
        public BusinessRuleException(string message)
            : base(message)
        {
        }
    }

    /// <summary>
    /// Единая точка доступа к SQLite-базе db/repair.db.
    /// </summary>
    internal static class DatabaseHandler
    {
        private const string DatabaseFolder = "db";
        private const string DatabaseFileName = "repair.db";

        private static string cachedDatabasePath;
        private static bool schemaChecked;

        static DatabaseHandler()
        {
            // Явная инициализация нативного провайдера SQLite (bundle_e_sqlite3).
            SQLitePCL.Batteries_V2.Init();
        }

        /// <summary>
        /// Путь к файлу базы данных. Файл ищется вверх по дереву каталогов от папки приложения.
        /// </summary>
        public static string DatabasePath
        {
            get
            {
                if (cachedDatabasePath == null)
                {
                    cachedDatabasePath = ResolveDatabasePath();
                }

                return cachedDatabasePath;
            }
        }

        public static string ConnectionString
        {
            get { return "Data Source=" + DatabasePath + ";Mode=ReadWrite"; }
        }

        public static bool DatabaseExists()
        {
            return File.Exists(DatabasePath);
        }

        /// <summary>
        /// Папка по умолчанию для резервных копий (Документы\RepairRequestorReserveCopies).
        /// </summary>
        public static string DefaultBackupFolder
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "RepairRequestorReserveCopies");
            }
        }

        private static string ResolveDatabasePath()
        {
            DirectoryInfo directory = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);

            while (directory != null)
            {
                string candidate = Path.Combine(directory.FullName, DatabaseFolder, DatabaseFileName);
                if (File.Exists(candidate))
                {
                    return candidate;
                }

                directory = directory.Parent;
            }

            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, DatabaseFolder, DatabaseFileName);
        }

        /// <summary>
        /// Открывает соединение и включает контроль внешних ключей.
        /// Вызывающий код обязан освободить соединение (using).
        /// </summary>
        public static SqliteConnection OpenConnection()
        {
            string path = DatabasePath;
            if (!File.Exists(path))
            {
                throw new DatabaseUnavailableException(
                    "Файл базы данных не найден:" + Environment.NewLine + path + Environment.NewLine +
                    "Создайте базу командой SQL\\create_db.bat.");
            }

            try
            {
                SqliteConnection connection = new SqliteConnection(ConnectionString);
                connection.Open();

                if (!schemaChecked)
                {
                    EnsureSchema(connection);
                    schemaChecked = true;
                }

                using (SqliteCommand command = connection.CreateCommand())
                {
                    command.CommandText = "PRAGMA foreign_keys = ON;";
                    command.ExecuteNonQuery();
                }

                return connection;
            }
            catch (SqliteException exception)
            {
                throw new DatabaseUnavailableException(
                    "Не удалось подключиться к базе данных. Проверьте, что файл db\\repair.db не повреждён.",
                    exception);
            }
        }

        /// <summary>
        /// Проверяет логин и пароль по трём таблицам пользователей и определяет роль.
        /// </summary>
        public static AuthResult Authenticate(string login, string password)
        {
            using (SqliteConnection connection = OpenConnection())
            {
                UserRow admin = FindUser(connection, "ADMIN", login, password);
                if (admin != null)
                {
                    return AuthResult.Ok(new UserSession(admin.Id, admin.FullName, UserRole.Administrator));
                }

                UserRow specialist = FindSpecialist(connection, login, password);
                if (specialist != null)
                {
                    if (!specialist.IsActive)
                    {
                        return AuthResult.Fail("Учётная запись специалиста заблокирована. Обратитесь к администратору.");
                    }

                    return AuthResult.Ok(new UserSession(specialist.Id, specialist.FullName, UserRole.Specialist));
                }

                UserRow employee = FindUser(connection, "EMPLOYEE", login, password, true);
                if (employee != null)
                {
                    if (!employee.IsActive)
                    {
                        return AuthResult.Fail(
                            "Учётная запись ожидает подтверждения администратора или заблокирована.");
                    }

                    return AuthResult.Ok(new UserSession(employee.Id, employee.FullName, UserRole.Employee));
                }

                return AuthResult.Fail("Неверный логин или пароль.");
            }
        }

        /// <summary>
        /// Проверяет, есть ли в базе хотя бы одна учётная запись.
        /// Используется для первичной настройки администратора.
        /// </summary>
        public static bool HasAnyUser()
        {
            using (SqliteConnection connection = OpenConnection())
            using (SqliteCommand command = connection.CreateCommand())
            {
                command.CommandText =
                    "SELECT (SELECT COUNT(*) FROM ADMIN) + " +
                    "(SELECT COUNT(*) FROM EMPLOYEE) + " +
                    "(SELECT COUNT(*) FROM SPECIALIST);";
                return Convert.ToInt32(command.ExecuteScalar()) > 0;
            }
        }

        public static bool LoginExists(string login)
        {
            using (SqliteConnection connection = OpenConnection())
            {
                return LoginExists(connection, login);
            }
        }

        private static bool LoginExists(SqliteConnection connection, string login)
        {
            login = (login ?? string.Empty).Trim();
            if (login.Length == 0)
            {
                return false;
            }

            using (SqliteCommand command = connection.CreateCommand())
            {
                command.CommandText =
                    "SELECT (SELECT COUNT(*) FROM ADMIN WHERE login = $login) + " +
                    "(SELECT COUNT(*) FROM EMPLOYEE WHERE login = $login) + " +
                    "(SELECT COUNT(*) FROM SPECIALIST WHERE login = $login);";
                command.Parameters.AddWithValue("$login", login);
                return Convert.ToInt32(command.ExecuteScalar()) > 0;
            }
        }

        /// <summary>
        /// Создаёт первого администратора при пустой базе.
        /// </summary>
        public static void CreateAdmin(string fullName, string login, string password)
        {
            fullName = (fullName ?? string.Empty).Trim();
            login = (login ?? string.Empty).Trim();

            using (SqliteConnection connection = OpenConnection())
            {
                if (LoginExists(connection, login))
                {
                    throw new BusinessRuleException("Логин уже занят. Выберите другой.");
                }

                using (SqliteCommand command = connection.CreateCommand())
                {
                    command.CommandText =
                        "INSERT INTO ADMIN (full_name, login, password) " +
                        "VALUES ($fullName, $login, $password);";
                    command.Parameters.AddWithValue("$fullName", fullName);
                    command.Parameters.AddWithValue("$login", login);
                    command.Parameters.AddWithValue("$password", password ?? string.Empty);
                    command.ExecuteNonQuery();
                }
            }
        }

        /// <summary>
        /// Регистрирует сотрудника. Учётная запись ждёт подтверждения администратора.
        /// </summary>
        public static void RegisterEmployee(string fullName, string position, string department,
            string login, string password)
        {
            fullName = (fullName ?? string.Empty).Trim();
            login = (login ?? string.Empty).Trim();

            using (SqliteConnection connection = OpenConnection())
            {
                if (LoginExists(connection, login))
                {
                    throw new BusinessRuleException("Логин уже занят. Выберите другой.");
                }

                using (SqliteCommand command = connection.CreateCommand())
                {
                    command.CommandText =
                        "INSERT INTO EMPLOYEE (full_name, position, department, login, password, is_active) " +
                        "VALUES ($fullName, $position, $department, $login, $password, 0);";
                    command.Parameters.AddWithValue("$fullName", fullName);
                    command.Parameters.AddWithValue("$position", (position ?? string.Empty).Trim());
                    command.Parameters.AddWithValue("$department", (department ?? string.Empty).Trim());
                    command.Parameters.AddWithValue("$login", login);
                    command.Parameters.AddWithValue("$password", password ?? string.Empty);
                    command.ExecuteNonQuery();
                }
            }
        }

        /// <summary>
        /// Регистрирует специалиста. Учётная запись ждёт подтверждения администратора.
        /// </summary>
        public static void RegisterSpecialist(string fullName, string specialization,
            string login, string password)
        {
            fullName = (fullName ?? string.Empty).Trim();
            login = (login ?? string.Empty).Trim();

            using (SqliteConnection connection = OpenConnection())
            {
                if (LoginExists(connection, login))
                {
                    throw new BusinessRuleException("Логин уже занят. Выберите другой.");
                }

                using (SqliteCommand command = connection.CreateCommand())
                {
                    command.CommandText =
                        "INSERT INTO SPECIALIST (full_name, specialization, login, password, is_active) " +
                        "VALUES ($fullName, $specialization, $login, $password, 0);";
                    command.Parameters.AddWithValue("$fullName", fullName);
                    command.Parameters.AddWithValue("$specialization", (specialization ?? string.Empty).Trim());
                    command.Parameters.AddWithValue("$login", login);
                    command.Parameters.AddWithValue("$password", password ?? string.Empty);
                    command.ExecuteNonQuery();
                }
            }
        }

        /// <summary>
        /// Возвращает всех пользователей для экрана администратора.
        /// </summary>
        public static List<UserListItem> GetUsers()
        {
            List<UserListItem> users = new List<UserListItem>();

            using (SqliteConnection connection = OpenConnection())
            using (SqliteCommand command = connection.CreateCommand())
            {
                command.CommandText =
                    "SELECT id, 'ADMIN', full_name, login, NULL, NULL, NULL, 1 FROM ADMIN " +
                    "UNION ALL " +
                    "SELECT id, 'EMPLOYEE', full_name, login, position, department, NULL, is_active FROM EMPLOYEE " +
                    "UNION ALL " +
                    "SELECT id, 'SPECIALIST', full_name, login, NULL, NULL, specialization, is_active FROM SPECIALIST " +
                    "ORDER BY 2, 3;";

                using (SqliteDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        string roleCode = reader.GetString(1);
                        UserRole role;
                        if (roleCode == "ADMIN")
                        {
                            role = UserRole.Administrator;
                        }
                        else if (roleCode == "SPECIALIST")
                        {
                            role = UserRole.Specialist;
                        }
                        else
                        {
                            role = UserRole.Employee;
                        }

                        users.Add(new UserListItem
                        {
                            Id = reader.GetInt32(0),
                            Role = role,
                            FullName = reader.GetString(2),
                            Login = reader.GetString(3),
                            Position = reader.IsDBNull(4) ? string.Empty : reader.GetString(4),
                            Department = reader.IsDBNull(5) ? string.Empty : reader.GetString(5),
                            Specialization = reader.IsDBNull(6) ? string.Empty : reader.GetString(6),
                            IsActive = reader.GetInt32(7) == 1
                        });
                    }
                }
            }

            return users;
        }

        /// <summary>
        /// Подтверждает или блокирует сотрудника/специалиста.
        /// </summary>
        public static void SetUserActive(UserRole role, int userId, bool active)
        {
            string tableName;
            if (role == UserRole.Employee)
            {
                tableName = "EMPLOYEE";
            }
            else if (role == UserRole.Specialist)
            {
                tableName = "SPECIALIST";
            }
            else
            {
                throw new BusinessRuleException("Учётная запись администратора не блокируется.");
            }

            using (SqliteConnection connection = OpenConnection())
            using (SqliteCommand command = connection.CreateCommand())
            {
                command.CommandText =
                    "UPDATE " + tableName + " SET is_active = $active WHERE id = $id;";
                command.Parameters.AddWithValue("$active", active ? 1 : 0);
                command.Parameters.AddWithValue("$id", userId);

                if (command.ExecuteNonQuery() == 0)
                {
                    throw new BusinessRuleException("Пользователь не найден. Обновите список.");
                }
            }
        }

        /// <summary>
        /// Удаляет неподтверждённую регистрацию сотрудника или специалиста.
        /// </summary>
        public static void RejectUser(UserRole role, int userId)
        {
            string tableName;
            if (role == UserRole.Employee)
            {
                tableName = "EMPLOYEE";
            }
            else if (role == UserRole.Specialist)
            {
                tableName = "SPECIALIST";
            }
            else
            {
                throw new BusinessRuleException("Администратора нельзя отклонить.");
            }

            using (SqliteConnection connection = OpenConnection())
            using (SqliteCommand command = connection.CreateCommand())
            {
                command.CommandText =
                    "DELETE FROM " + tableName + " WHERE id = $id AND is_active = 0;";
                command.Parameters.AddWithValue("$id", userId);

                if (command.ExecuteNonQuery() == 0)
                {
                    throw new BusinessRuleException(
                        "Отклонить можно только неподтверждённую регистрацию.");
                }
            }
        }

        /// <summary>
        /// Возвращает список заявок с расшифровкой справочных полей.
        /// При userId >= 0 — только заявки этого сотрудника,
        /// иначе (специалист/администратор) — все заявки.
        /// </summary>
        public static List<RequestListItem> GetRequests(int userId)
        {
            List<RequestListItem> requests = new List<RequestListItem>();

            using (SqliteConnection connection = OpenConnection())
            using (SqliteCommand command = connection.CreateCommand())
            {
                string whereClause = userId >= 0 ? " WHERE r.employee_id = $userId " : " ";

                command.CommandText =
                    "SELECT r.id, e.full_name, et.name, r.problem_description, r.created_at, " +
                    "s.full_name, st.name, st.id, r.specialist_id " +
                    "FROM REQUEST r " +
                    "JOIN EMPLOYEE e ON e.id = r.employee_id " +
                    "JOIN EQUIPMENT_TYPE et ON et.id = r.equipment_type_id " +
                    "JOIN STATUS st ON st.id = r.status_id " +
                    "LEFT JOIN SPECIALIST s ON s.id = r.specialist_id " +
                    whereClause +
                    "ORDER BY r.created_at DESC, r.id DESC;";

                if (userId >= 0)
                {
                    command.Parameters.AddWithValue("$userId", userId);
                }

                using (SqliteDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        requests.Add(new RequestListItem
                        {
                            Id = reader.GetInt32(0),
                            EmployeeName = reader.GetString(1),
                            EquipmentTypeName = reader.GetString(2),
                            ProblemDescription = reader.GetString(3),
                            CreatedAt = reader.GetString(4),
                            SpecialistName = reader.IsDBNull(5) ? string.Empty : reader.GetString(5),
                            StatusName = reader.GetString(6),
                            StatusId = reader.GetInt32(7),
                            SpecialistId = reader.IsDBNull(8) ? (int?)null : reader.GetInt32(8)
                        });
                    }
                }
            }

            return requests;
        }

        /// <summary>
        /// Возвращает справочник типов оборудования (таблица EQUIPMENT_TYPE)
        /// для заполнения выпадающего списка в форме заявки.
        /// </summary>
        public static List<RequestTypeItem> GetEquipmentTypes()
        {
            List<RequestTypeItem> items = new List<RequestTypeItem>();

            using (SqliteConnection connection = OpenConnection())
            using (SqliteCommand command = connection.CreateCommand())
            {
                command.CommandText = "SELECT id, name FROM EQUIPMENT_TYPE ORDER BY name;";

                using (SqliteDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        items.Add(new RequestTypeItem
                        {
                            Id = reader.GetInt32(0),
                            Name = reader.GetString(1)
                        });
                    }
                }
            }

            return items;
        }

        /// <summary>
        /// Создаёт новую заявку. Статус новой заявки — «Новая», исполнитель не назначен.
        /// </summary>
        public static void CreateRequest(int employeeId, int equipmentTypeId, string problemDescription)
        {
            using (SqliteConnection connection = OpenConnection())
            using (SqliteCommand command = connection.CreateCommand())
            {
                command.CommandText =
                    "INSERT INTO REQUEST (employee_id, equipment_type_id, status_id, problem_description) " +
                    "VALUES ($employeeId, $equipmentTypeId, " +
                    "(SELECT id FROM STATUS WHERE name = $newStatus), $problem);";
                command.Parameters.AddWithValue("$employeeId", employeeId);
                command.Parameters.AddWithValue("$equipmentTypeId", equipmentTypeId);
                command.Parameters.AddWithValue("$newStatus", RequestStatus.New);
                command.Parameters.AddWithValue("$problem", (problemDescription ?? string.Empty).Trim());
                command.ExecuteNonQuery();
            }
        }

        /// <summary>
        /// Обновляет тип оборудования и описание проблемы у заявки сотрудника.
        /// Редактировать можно только свою заявку в статусах «Новая» или «В работе».
        /// </summary>
        public static void UpdateRequest(int requestId, int employeeId, int equipmentTypeId, string problemDescription)
        {
            using (SqliteConnection connection = OpenConnection())
            {
                using (SqliteCommand check = connection.CreateCommand())
                {
                    check.CommandText =
                        "SELECT COUNT(*) FROM REQUEST " +
                        "WHERE id = $requestId AND employee_id = $employeeId " +
                        "AND status_id IN (SELECT id FROM STATUS WHERE name IN ($newStatus, $inProgressStatus));";
                    check.Parameters.AddWithValue("$requestId", requestId);
                    check.Parameters.AddWithValue("$employeeId", employeeId);
                    check.Parameters.AddWithValue("$newStatus", RequestStatus.New);
                    check.Parameters.AddWithValue("$inProgressStatus", RequestStatus.InProgress);

                    if (Convert.ToInt32(check.ExecuteScalar()) == 0)
                    {
                        throw new BusinessRuleException(
                            "Заявку нельзя изменить: она уже выполнена или принадлежит другому сотруднику.");
                    }
                }

                using (SqliteCommand command = connection.CreateCommand())
                {
                    command.CommandText =
                        "UPDATE REQUEST SET equipment_type_id = $equipmentTypeId, " +
                        "problem_description = $problem, updated_at = CURRENT_TIMESTAMP " +
                        "WHERE id = $requestId;";
                    command.Parameters.AddWithValue("$requestId", requestId);
                    command.Parameters.AddWithValue("$equipmentTypeId", equipmentTypeId);
                    command.Parameters.AddWithValue("$problem", (problemDescription ?? string.Empty).Trim());
                    command.ExecuteNonQuery();
                }
            }
        }

        /// <summary>
        /// Специалист берёт заявку в работу. Разрешено для «Новая» и «В работе»:
        /// заявка закрепляется за текущим специалистом, даже если была назначена другому.
        /// </summary>
        public static void TakeRequestInWork(int requestId, int specialistId)
        {
            using (SqliteConnection connection = OpenConnection())
            using (SqliteTransaction transaction = connection.BeginTransaction())
            {
                try
                {
                    string statusName = GetRequestStatus(connection, transaction, requestId);

                    if (statusName == RequestStatus.Completed)
                    {
                        throw new BusinessRuleException("Выполненную заявку нельзя взять в работу.");
                    }

                    if (statusName != RequestStatus.New && statusName != RequestStatus.InProgress)
                    {
                        throw new BusinessRuleException("Эту заявку нельзя взять в работу.");
                    }

                    using (SqliteCommand command = connection.CreateCommand())
                    {
                        command.Transaction = transaction;
                        command.CommandText =
                            "UPDATE REQUEST SET " +
                            "status_id = (SELECT id FROM STATUS WHERE name = $inProgressStatus), " +
                            "specialist_id = $specialistId, " +
                            "completed_at = NULL, " +
                            "updated_at = CURRENT_TIMESTAMP " +
                            "WHERE id = $requestId " +
                            "AND status_id IN (SELECT id FROM STATUS WHERE name IN ($newStatus, $inProgressStatus));";
                        command.Parameters.AddWithValue("$requestId", requestId);
                        command.Parameters.AddWithValue("$specialistId", specialistId);
                        command.Parameters.AddWithValue("$newStatus", RequestStatus.New);
                        command.Parameters.AddWithValue("$inProgressStatus", RequestStatus.InProgress);

                        if (command.ExecuteNonQuery() == 0)
                        {
                            throw new BusinessRuleException(
                                "Статус заявки уже изменился. Обновите список и повторите действие.");
                        }
                    }

                    transaction.Commit();
                }
                catch
                {
                    transaction.Rollback();
                    throw;
                }
            }
        }

        /// <summary>
        /// Специалист завершает заявку, которая находится в работе и назначена на него.
        /// </summary>
        public static void CompleteRequest(int requestId, int specialistId)
        {
            using (SqliteConnection connection = OpenConnection())
            using (SqliteTransaction transaction = connection.BeginTransaction())
            {
                try
                {
                    string statusName = GetRequestStatus(connection, transaction, requestId);

                    if (statusName != RequestStatus.InProgress)
                    {
                        throw new BusinessRuleException("Завершить можно только заявку в статусе «В работе».");
                    }

                    using (SqliteCommand command = connection.CreateCommand())
                    {
                        command.Transaction = transaction;
                        command.CommandText =
                            "UPDATE REQUEST SET " +
                            "status_id = (SELECT id FROM STATUS WHERE name = $completedStatus), " +
                            "completed_at = CURRENT_TIMESTAMP, " +
                            "updated_at = CURRENT_TIMESTAMP " +
                            "WHERE id = $requestId AND specialist_id = $specialistId " +
                            "AND status_id = (SELECT id FROM STATUS WHERE name = $inProgressStatus);";
                        command.Parameters.AddWithValue("$requestId", requestId);
                        command.Parameters.AddWithValue("$specialistId", specialistId);
                        command.Parameters.AddWithValue("$completedStatus", RequestStatus.Completed);
                        command.Parameters.AddWithValue("$inProgressStatus", RequestStatus.InProgress);

                        if (command.ExecuteNonQuery() == 0)
                        {
                            throw new BusinessRuleException(
                                "Заявка не назначена на вас. Сначала возьмите её в работу.");
                        }
                    }

                    transaction.Commit();
                }
                catch
                {
                    transaction.Rollback();
                    throw;
                }
            }
        }

        /// <summary>
        /// Читает название текущего статуса заявки. Вызывается внутри транзакции.
        /// </summary>
        private static string GetRequestStatus(SqliteConnection connection, SqliteTransaction transaction, int requestId)
        {
            using (SqliteCommand command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.CommandText =
                    "SELECT st.name FROM REQUEST r JOIN STATUS st ON st.id = r.status_id WHERE r.id = $requestId;";
                command.Parameters.AddWithValue("$requestId", requestId);

                object result = command.ExecuteScalar();
                if (result == null)
                {
                    throw new BusinessRuleException("Заявка не найдена. Обновите список.");
                }

                return Convert.ToString(result);
            }
        }

        /// <summary>
        /// Считает количество заявок по каждому статусу из справочника STATUS.
        /// Статусы без заявок возвращаются с нулём.
        /// </summary>
        public static List<StatusReportItem> GetStatusReport()
        {
            List<StatusReportItem> items = new List<StatusReportItem>();

            using (SqliteConnection connection = OpenConnection())
            using (SqliteCommand command = connection.CreateCommand())
            {
                command.CommandText =
                    "SELECT st.name, COUNT(r.id) " +
                    "FROM STATUS st " +
                    "LEFT JOIN REQUEST r ON r.status_id = st.id " +
                    "GROUP BY st.id, st.name, st.sort_order " +
                    "ORDER BY st.sort_order, st.id;";

                using (SqliteDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        items.Add(new StatusReportItem
                        {
                            StatusName = reader.GetString(0),
                            Count = reader.GetInt32(1)
                        });
                    }
                }
            }

            return items;
        }

        /// <summary>
        /// Удаляет заявку сотрудника. Сотрудник может удалить любую свою заявку.
        /// </summary>
        public static void DeleteRequest(int requestId, int employeeId)
        {
            using (SqliteConnection connection = OpenConnection())
            using (SqliteCommand command = connection.CreateCommand())
            {
                command.CommandText = "DELETE FROM REQUEST WHERE id = $requestId AND employee_id = $employeeId;";
                command.Parameters.AddWithValue("$requestId", requestId);
                command.Parameters.AddWithValue("$employeeId", employeeId);

                if (command.ExecuteNonQuery() == 0)
                {
                    throw new BusinessRuleException(
                        "Заявка не найдена или принадлежит другому сотруднику.");
                }
            }
        }

        // Имена таблиц передаются только из констант внутри этого класса.
        private static UserRow FindUser(SqliteConnection connection, string tableName, string login,
            string password, bool includeActive = false)
        {
            using (SqliteCommand command = connection.CreateCommand())
            {
                command.CommandText =
                    "SELECT id, full_name" + (includeActive ? ", is_active" : string.Empty) +
                    " FROM " + tableName +
                    " WHERE login = $login AND password = $password LIMIT 1;";
                command.Parameters.AddWithValue("$login", login);
                command.Parameters.AddWithValue("$password", password);

                using (SqliteDataReader reader = command.ExecuteReader())
                {
                    if (!reader.Read())
                    {
                        return null;
                    }

                    return new UserRow
                    {
                        Id = reader.GetInt32(0),
                        FullName = reader.GetString(1),
                        IsActive = includeActive ? reader.GetInt32(2) == 1 : true
                    };
                }
            }
        }

        private static UserRow FindSpecialist(SqliteConnection connection, string login, string password)
        {
            using (SqliteCommand command = connection.CreateCommand())
            {
                command.CommandText =
                    "SELECT id, full_name, is_active FROM SPECIALIST " +
                    "WHERE login = $login AND password = $password LIMIT 1;";
                command.Parameters.AddWithValue("$login", login);
                command.Parameters.AddWithValue("$password", password);

                using (SqliteDataReader reader = command.ExecuteReader())
                {
                    if (!reader.Read())
                    {
                        return null;
                    }

                    return new UserRow
                    {
                        Id = reader.GetInt32(0),
                        FullName = reader.GetString(1),
                        IsActive = reader.GetInt32(2) == 1
                    };
                }
            }
        }

        private sealed class UserRow
        {
            public int Id;
            public string FullName;
            public bool IsActive;
        }

        /// <summary>
        /// Доводит схему существующей базы до актуальной версии.
        /// Нужно для баз, созданных до появления колонки is_active у сотрудников.
        /// </summary>
        private static void EnsureSchema(SqliteConnection connection)
        {
            if (!ColumnExists(connection, "EMPLOYEE", "is_active"))
            {
                using (SqliteCommand command = connection.CreateCommand())
                {
                    command.CommandText =
                        "ALTER TABLE EMPLOYEE ADD COLUMN is_active INTEGER NOT NULL DEFAULT 1 " +
                        "CHECK (is_active IN (0, 1));";
                    command.ExecuteNonQuery();
                }
            }
        }

        private static bool ColumnExists(SqliteConnection connection, string tableName, string columnName)
        {
            using (SqliteCommand command = connection.CreateCommand())
            {
                command.CommandText = "PRAGMA table_info(" + tableName + ");";

                using (SqliteDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        if (string.Equals(reader.GetString(1), columnName, StringComparison.OrdinalIgnoreCase))
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private static readonly string[] RequiredTables =
        {
            "EMPLOYEE", "ADMIN", "SPECIALIST", "EQUIPMENT_TYPE", "STATUS", "REQUEST"
        };

        /// <summary>
        /// Создаёт резервную копию базы данных в указанный файл.
        /// Использует VACUUM INTO — SQLite сам делает согласованную копию даже на «живой» базе.
        /// </summary>
        public static void BackupDBToFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                throw new ArgumentException("Не указан путь для резервной копии.", nameof(filePath));
            }

            string destination = Path.GetFullPath(filePath);

            string directory = Path.GetDirectoryName(destination);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            // VACUUM INTO не перезаписывает существующий файл — удаляем его заранее.
            if (File.Exists(destination))
            {
                File.Delete(destination);
            }

            using (SqliteConnection connection = OpenConnection())
            using (SqliteCommand command = connection.CreateCommand())
            {
                // Путь подставляется литералом, поэтому экранируем одинарные кавычки.
                command.CommandText = "VACUUM INTO '" + destination.Replace("'", "''") + "';";
                command.ExecuteNonQuery();
            }
        }

        /// <summary>
        /// Заменяет текущую базу данных выбранным файлом резервной копии.
        /// Перед заменой сохраняет копию текущей базы рядом с ней (возвращает её путь).
        /// </summary>
        public static string RestoreDBFromFile(string sourceFilePath)
        {
            if (string.IsNullOrWhiteSpace(sourceFilePath))
            {
                throw new ArgumentException("Не указан файл резервной копии.", nameof(sourceFilePath));
            }

            string source = Path.GetFullPath(sourceFilePath);
            string target = Path.GetFullPath(DatabasePath);

            if (!File.Exists(source))
            {
                throw new FileNotFoundException("Файл резервной копии не найден.", source);
            }

            if (string.Equals(source, target, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Выбранный файл уже является текущей базой данных.");
            }

            EnsureValidDatabase(source);

            // Отпускаем соединения из пула, иначе файл базы останется заблокированным.
            SqliteConnection.ClearAllPools();

            string targetDirectory = Path.GetDirectoryName(target);
            if (!string.IsNullOrEmpty(targetDirectory) && !Directory.Exists(targetDirectory))
            {
                Directory.CreateDirectory(targetDirectory);
            }

            string backupPath = null;
            if (File.Exists(target))
            {
                string backupFolder = DefaultBackupFolder;
                Directory.CreateDirectory(backupFolder);

                backupPath = Path.Combine(
                    backupFolder,
                    "repair-db-before-restore-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".db");

                File.Copy(target, backupPath, true);
            }

            DeleteSidecarFiles(target);
            File.Copy(source, target, true);

            // Схема восстановленной базы может отличаться — проверим её заново.
            schemaChecked = false;

            return backupPath;
        }

        /// <summary>
        /// Проверяет, что файл — корректная база SQLite с ожидаемым набором таблиц.
        /// </summary>
        private static void EnsureValidDatabase(string filePath)
        {
            try
            {
                SqliteConnectionStringBuilder builder = new SqliteConnectionStringBuilder
                {
                    DataSource = filePath,
                    Mode = SqliteOpenMode.ReadOnly
                };

                using (SqliteConnection connection = new SqliteConnection(builder.ToString()))
                {
                    connection.Open();

                    using (SqliteCommand command = connection.CreateCommand())
                    {
                        command.CommandText = "PRAGMA integrity_check;";
                        string result = Convert.ToString(command.ExecuteScalar());
                        if (!string.Equals(result, "ok", StringComparison.OrdinalIgnoreCase))
                        {
                            throw new DatabaseUnavailableException(
                                "Файл повреждён: проверка целостности базы данных не пройдена.");
                        }
                    }

                    HashSet<string> tables = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    using (SqliteCommand command = connection.CreateCommand())
                    {
                        command.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table';";
                        using (SqliteDataReader reader = command.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                tables.Add(reader.GetString(0));
                            }
                        }
                    }

                    foreach (string tableName in RequiredTables)
                    {
                        if (!tables.Contains(tableName))
                        {
                            throw new DatabaseUnavailableException(
                                "В выбранном файле нет таблицы " + tableName + "." + Environment.NewLine +
                                "Это не база данных системы учёта заявок.");
                        }
                    }
                }
            }
            catch (SqliteException exception)
            {
                throw new DatabaseUnavailableException(
                    "Выбранный файл не является корректной базой данных SQLite.", exception);
            }
        }

        /// <summary>
        /// Удаляет служебные файлы SQLite (-wal, -shm, -journal), оставшиеся от старой базы.
        /// </summary>
        private static void DeleteSidecarFiles(string databasePath)
        {
            string[] suffixes = { "-wal", "-shm", "-journal" };

            foreach (string suffix in suffixes)
            {
                string sidecar = databasePath + suffix;
                if (File.Exists(sidecar))
                {
                    File.Delete(sidecar);
                }
            }
        }
    }
}

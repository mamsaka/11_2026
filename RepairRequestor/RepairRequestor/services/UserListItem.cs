using System;

namespace RepairRequestor.services
{
    /// <summary>
    /// Строка списка пользователей для экрана администратора.
    /// Объединяет данные трёх таблиц: ADMIN, EMPLOYEE, SPECIALIST.
    /// </summary>
    public sealed class UserListItem
    {
        public int Id { get; set; }

        public UserRole Role { get; set; }

        public string FullName { get; set; }

        public string Login { get; set; }

        public string Position { get; set; }

        public string Department { get; set; }

        public string Specialization { get; set; }

        public bool IsActive { get; set; }

        public string RoleName
        {
            get
            {
                switch (Role)
                {
                    case UserRole.Administrator:
                        return "Администратор";
                    case UserRole.Specialist:
                        return "Специалист";
                    default:
                        return "Сотрудник";
                }
            }
        }

        public string StateName
        {
            get
            {
                if (Role == UserRole.Administrator)
                {
                    return "Активен";
                }

                return IsActive ? "Активен" : "Ожидает подтверждения";
            }
        }

        public string Details
        {
            get
            {
                if (Role == UserRole.Employee)
                {
                    return BuildDetails(Position, Department);
                }

                if (Role == UserRole.Specialist)
                {
                    return BuildDetails(Specialization, null);
                }

                return string.Empty;
            }
        }

        private static string BuildDetails(string first, string second)
        {
            bool hasFirst = !string.IsNullOrWhiteSpace(first);
            bool hasSecond = !string.IsNullOrWhiteSpace(second);

            if (hasFirst && hasSecond)
            {
                return first.Trim() + ", " + second.Trim();
            }

            if (hasFirst)
            {
                return first.Trim();
            }

            return hasSecond ? second.Trim() : string.Empty;
        }
    }
}

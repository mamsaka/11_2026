namespace RepairRequestor.services
{
    /// <summary>
    /// Названия статусов заявки из справочника STATUS.
    /// Хранятся в одном месте, чтобы не дублировать строки по всему коду.
    /// </summary>
    public static class RequestStatus
    {
        public const string New = "Новая";
        public const string InProgress = "В работе";
        public const string Completed = "Выполнена";
    }
}

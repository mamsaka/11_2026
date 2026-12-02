namespace RepairRequestor.services
{
    /// <summary>
    /// Строка отчёта: статус заявки и количество заявок в этом статусе.
    /// </summary>
    public sealed class StatusReportItem
    {
        public string StatusName { get; set; }

        public int Count { get; set; }
    }
}

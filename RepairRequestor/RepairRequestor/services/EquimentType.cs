namespace RepairRequestor.services
{
    /// <summary>
    /// Элемент справочника типов оборудования (строка таблицы EQUIPMENT_TYPE).
    /// Используется как элемент выпадающего списка в форме заявки.
    /// </summary>
    public sealed class RequestTypeItem
    {
        public int Id { get; set; }

        public string Name { get; set; }

        /// <summary>
        /// Что показывать в выпадающем списке — название типа оборудования.
        /// </summary>
        public override string ToString()
        {
            return Name;
        }
    }
}
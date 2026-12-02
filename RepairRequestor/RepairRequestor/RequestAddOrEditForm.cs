using System;
using System.Windows.Forms;
using RepairRequestor.services;

namespace RepairRequestor
{
    /// <summary>
    /// Форма создания и редактирования заявки.
    /// В режиме редактирования заполняется данными выбранной заявки
    /// и данными пользователя, который её открыл.
    /// </summary>
    public partial class RequestAddOrEditForm : Form
    {
        private readonly RequestListItem request;
        private readonly UserSession currentUser;

        public RequestAddOrEditForm()
        {
            InitializeComponent();
        }

        public RequestAddOrEditForm(RequestListItem request, UserSession currentUser)
            : this()
        {
            this.request = request;
            this.currentUser = currentUser;

            FillRequest();
        }

        private void FillRequest()
        {
            LoadEquipmentTypes();

            if (request == null)
            {
                Text = "Новая заявка";
                StatusTextBox.Text = "Новая";

                // Сотрудник оформляет заявку на себя — подставляем его ФИО.
                if (currentUser != null && currentUser.Role == UserRole.Employee)
                {
                    EmployeeTextBox.Text = currentUser.FullName;
                }

                return;
            }

            Text = "Заявка №" + request.Id;

            EmployeeTextBox.Text = request.EmployeeName;
            SelectEquipmentType(request.EquipmentTypeName);
            StatusTextBox.Text = request.StatusName;
            SpecialistTextBox.Text = request.SpecialistName;
            CreatedAtTextBox.Text = request.CreatedAt;
            ProblemTextBox.Text = request.ProblemDescription;
        }

        /// <summary>
        /// Заполняет выпадающий список названиями типов оборудования из таблицы EQUIPMENT_TYPE.
        /// </summary>
        private void LoadEquipmentTypes()
        {
            try
            {
                EquipmentComboBox.DataSource = DatabaseHandler.GetEquipmentTypes();
            }
            catch (DatabaseUnavailableException exception)
            {
                MessageBox.Show(
                    this,
                    exception.Message,
                    "Ошибка базы данных",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
        }

        /// <summary>
        /// Выбирает в списке тип оборудования по его названию (режим редактирования).
        /// </summary>
        private void SelectEquipmentType(string typeName)
        {
            if (string.IsNullOrEmpty(typeName))
            {
                return;
            }

            foreach (RequestTypeItem item in EquipmentComboBox.Items)
            {
                if (string.Equals(item.Name, typeName, StringComparison.Ordinal))
                {
                    EquipmentComboBox.SelectedItem = item;
                    return;
                }
            }
        }

        /// <summary>
        /// Проверяет корректность введённых данных перед сохранением заявки.
        /// </summary>
        private bool ValidateInput()
        {
            bool _valid = true;

            if (!(EquipmentComboBox.SelectedItem is RequestTypeItem))
            {
                MessageBox.Show(
                    this,
                    "Выберите тип оборудования.",
                    "Проверка данных",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);

                EquipmentComboBox.Focus();
                _valid = false;
            }

            if (string.IsNullOrWhiteSpace(ProblemTextBox.Text))
            {
                MessageBox.Show(
                    this,
                    "Опишите проблему.",
                    "Проверка данных",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);

                ProblemTextBox.Focus();
                _valid = false;
            }

            return _valid;
        }

        private void SaveButton_Click(object sender, EventArgs e)
        {
            RequestTypeItem selectedType = EquipmentComboBox.SelectedItem as RequestTypeItem;

            if (ValidateInput())
            {
                try
                {
                    if (request == null)
                    {
                        DatabaseHandler.CreateRequest(currentUser.Id, selectedType.Id, ProblemTextBox.Text);
                    }
                    else
                    {
                        DatabaseHandler.UpdateRequest(request.Id, selectedType.Id, ProblemTextBox.Text);
                    }

                    DialogResult = DialogResult.OK;
                    Close();
                }
                catch (DatabaseUnavailableException exception)
                {
                    MessageBox.Show(
                        this,
                        exception.Message,
                        "Ошибка базы данных",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                }
                catch (Exception exception)
                {
                    MessageBox.Show(
                        this,
                        "Не удалось сохранить заявку." + Environment.NewLine + exception.Message,
                        "Ошибка",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                }
            }
        }
    }
}

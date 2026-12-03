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
        private const int MinProblemLength = 10;
        private const int MaxProblemLength = 2000;

        private readonly RequestListItem request;
        private readonly UserSession currentUser;
        private bool canEdit;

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
                StatusTextBox.Text = RequestStatus.New;
                SpecialistTextBox.Text = "Не назначен";

                // Сотрудник оформляет заявку на себя — подставляем его ФИО.
                if (currentUser != null && currentUser.Role == UserRole.Employee)
                {
                    EmployeeTextBox.Text = currentUser.FullName;
                }

                canEdit = currentUser != null && currentUser.Role == UserRole.Employee;
                ApplyPermissions();
                return;
            }

            Text = "Заявка №" + request.Id;

            EmployeeTextBox.Text = request.EmployeeName;
            SelectEquipmentType(request.EquipmentTypeName);
            StatusTextBox.Text = request.StatusName;
            SpecialistTextBox.Text = string.IsNullOrEmpty(request.SpecialistName)
                ? "Не назначен"
                : request.SpecialistName;
            CreatedAtTextBox.Text = request.CreatedAt;
            ProblemTextBox.Text = request.ProblemDescription;

            // Сотрудник может менять только свою заявку до её выполнения.
            canEdit = currentUser != null
                && currentUser.Role == UserRole.Employee
                && (request.StatusName == RequestStatus.New
                    || request.StatusName == RequestStatus.InProgress);
            ApplyPermissions();
        }

        /// <summary>
        /// Поля «Статус» и «Исполнитель» заполняются только логикой приложения.
        /// </summary>
        private void ApplyPermissions()
        {
            EquipmentComboBox.Enabled = canEdit;
            ProblemTextBox.ReadOnly = !canEdit;
            SaveButton.Visible = canEdit;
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
            if (!(EquipmentComboBox.SelectedItem is RequestTypeItem))
            {
                MessageBox.Show(
                    this,
                    "Выберите тип оборудования.",
                    "Проверка данных",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);

                EquipmentComboBox.Focus();
                return false;
            }

            string problem = ProblemTextBox.Text.Trim();

            if (problem.Length == 0)
            {
                MessageBox.Show(
                    this,
                    "Опишите проблему.",
                    "Проверка данных",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);

                ProblemTextBox.Focus();
                return false;
            }

            if (problem.Length < MinProblemLength)
            {
                MessageBox.Show(
                    this,
                    "Описание проблемы должно содержать не менее " +
                    MinProblemLength + " символов.",
                    "Проверка данных",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);

                ProblemTextBox.Focus();
                return false;
            }

            if (problem.Length > MaxProblemLength)
            {
                MessageBox.Show(
                    this,
                    "Описание проблемы не должно превышать " +
                    MaxProblemLength + " символов.",
                    "Проверка данных",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);

                ProblemTextBox.Focus();
                return false;
            }

            return true;
        }

        private void SaveButton_Click(object sender, EventArgs e)
        {
            if (!canEdit)
            {
                return;
            }

            RequestTypeItem selectedType = EquipmentComboBox.SelectedItem as RequestTypeItem;

            if (!ValidateInput())
            {
                return;
            }

            string problem = ProblemTextBox.Text.Trim();

            try
            {
                if (request == null)
                {
                    DatabaseHandler.CreateRequest(currentUser.Id, selectedType.Id, problem);
                }
                else
                {
                    DatabaseHandler.UpdateRequest(
                        request.Id, currentUser.Id, selectedType.Id, problem);
                }

                DialogResult = DialogResult.OK;
                Close();
            }
            catch (BusinessRuleException exception)
            {
                MessageBox.Show(
                    this,
                    exception.Message,
                    "Действие недоступно",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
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

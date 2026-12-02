using RepairRequestor.services;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace RepairRequestor
{
    public partial class MainForm : Form
    {
        private readonly UserSession currentUser;

        /// <summary>
        /// Статус ячейки до начала редактирования — нужен, чтобы вернуть
        /// прежнее значение, если специалист выбрал недопустимый статус.
        /// </summary>
        private string statusBeforeEdit;

        public MainForm(UserSession user)
        {
            currentUser = user ?? throw new ArgumentNullException(nameof(user));

            InitializeComponent();

            bool isAdministrator = currentUser.Role == UserRole.Administrator;
            bool isSpecialist = currentUser.Role == UserRole.Specialist;

            // Специальные настройки для администратора
            if (isAdministrator)
            {
                ReserveCopyButton.Visible = true;
                RestoreButton.Visible = true;
                ReportButton.Visible = true;
            }

            // Специальные настройки для специалиста
            if (isSpecialist)
            {
                RequestsGrid.CellDoubleClick -= RequestsGrid_CellDoubleClick;

                var colStatus = new DataGridViewComboBoxColumn
                {
                    Name = "colStatus",
                    HeaderText = "Статус",
                    DataPropertyName = nameof(RequestListItem.StatusName),
                    // Список статусов берём из справочника STATUS, чтобы в нём
                    // были все значения, которые встречаются в базе. Иначе
                    // DataGridViewComboBoxCell падает с ArgumentException.
                    DataSource = LoadStatusNames(),
                    DisplayStyle = DataGridViewComboBoxDisplayStyle.DropDownButton,
                    ReadOnly = false
                };

                int index = RequestsGrid.Columns["colStatus"].Index;
                RequestsGrid.Columns.RemoveAt(index);
                RequestsGrid.Columns.Insert(index, colStatus);
                RequestsGrid.CellBeginEdit += RequestsGrid_CellBeginEdit;
                RequestsGrid.CellEndEdit += RequestsGrid_CellEndEdit;
                RequestsGrid.CellValueChanged += RequestsGrid_CellValueChanged;
                RequestsGrid.DataError += RequestsGrid_DataError;
            }

            // Сотрудник может создавать новые заявки.
            AddButton.Visible = currentUser.Role == UserRole.Employee;

            UserInfoLabel.Text = currentUser.FullName;
            RoleLabel.Text = "Роль: " + currentUser.RoleDisplayName;

            LoadRequests();
            InitializeSearchAndFilter();
        }

        /// <summary>
        /// Загружает названия статусов из БД. Если база недоступна, возвращает
        /// стандартный набор, чтобы колонка статусов оставалась работоспособной.
        /// </summary>
        private static List<string> LoadStatusNames()
        {
            try
            {
                return DatabaseHandler.GetStatuses();
            }
            catch (DatabaseUnavailableException)
            {
                return new List<string> { "Новая", "В работе", "Выполнена" };
            }
        }

        private void LoadRequests()
        {
            statusBeforeEdit = null;

            try
            {
                int userId = currentUser.Role == UserRole.Employee ? currentUser.Id : -1;
                List<RequestListItem> requests = DatabaseHandler.GetRequests(userId);
                allRequests = requests;
                RequestsGrid.DataSource = requests;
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
            catch (Exception)
            {
                MessageBox.Show(
                    this,
                    "Не удалось загрузить список заявок.",
                    "Ошибка",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
        }

        private void LogoutButton_Click(object sender, EventArgs e)
        {
            Close();
        }

        private void ReserveCopyButton_Click(object sender, EventArgs e)
        {
            string defaultFolder = DatabaseHandler.DefaultBackupFolder;

            // Папку нужно создать ДО показа диалога: на несуществующий
            // InitialDirectory SaveFileDialog молча откроется в «Документах».
            try
            {
                Directory.CreateDirectory(defaultFolder);
            }
            catch (Exception exception)
            {
                System.Diagnostics.Debug.WriteLine(exception);
            }

            using (SaveFileDialog dialog = new SaveFileDialog
            {
                Filter = "База данных SQLite (*.db)|*.db|Все файлы (*.*)|*.*",
                InitialDirectory = defaultFolder,
                FileName = "repair-db-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".db",
                AddExtension = true,
                DefaultExt = "db",
                OverwritePrompt = true
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                try
                {
                    DatabaseHandler.BackupDBToFile(dialog.FileName);

                    MessageBox.Show(
                        this,
                        "Резервная копия базы данных создана:" + Environment.NewLine + dialog.FileName,
                        "Готово",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
                catch (DatabaseUnavailableException exception)
                {
                    MessageBox.Show(this, exception.Message, "Ошибка базы данных",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                catch (IOException exception)
                {
                    MessageBox.Show(this,
                        "Не удалось записать файл. Возможно, он открыт в другой программе." +
                        Environment.NewLine + Environment.NewLine + exception.Message,
                        "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                catch (Exception exception)
                {
                    System.Diagnostics.Debug.WriteLine(exception);
                    MessageBox.Show(this, "Не удалось создать резервную копию базы данных.", "Ошибка",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void RestoreButton_Click(object sender, EventArgs e)
        {
            using (OpenFileDialog dialog = new OpenFileDialog
            {
                Filter = "База данных SQLite (*.db)|*.db|Все файлы (*.*)|*.*",
                InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                CheckFileExists = true,
                Multiselect = false
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                DialogResult confirm = MessageBox.Show(
                    this,
                    "Текущая база данных будет заменена выбранным файлом:" + Environment.NewLine +
                    dialog.FileName + Environment.NewLine + Environment.NewLine +
                    "Перед заменой автоматически создаётся копия текущей базы." + Environment.NewLine +
                    "Продолжить?",
                    "Восстановление базы данных",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning,
                    MessageBoxDefaultButton.Button2);

                if (confirm != DialogResult.Yes)
                {
                    return;
                }

                try
                {
                    string backupPath = DatabaseHandler.RestoreDBFromFile(dialog.FileName);
                    LoadRequests();

                    string message = "База данных восстановлена из файла:" + Environment.NewLine +
                                     dialog.FileName;
                    if (!string.IsNullOrEmpty(backupPath))
                    {
                        message += Environment.NewLine + Environment.NewLine +
                                   "Копия прежней базы сохранена:" + Environment.NewLine + backupPath;
                    }

                    MessageBox.Show(this, message, "Готово",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (DatabaseUnavailableException exception)
                {
                    MessageBox.Show(this, exception.Message, "Ошибка базы данных",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                catch (IOException exception)
                {
                    MessageBox.Show(this,
                        "Не удалось заменить файл базы данных. Возможно, он используется другой программой." +
                        Environment.NewLine + Environment.NewLine + exception.Message,
                        "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                catch (Exception exception)
                {
                    System.Diagnostics.Debug.WriteLine(exception);
                    MessageBox.Show(this, "Не удалось восстановить базу данных.", "Ошибка",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void RequestsGrid_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0)
            {
                return;
            }

            RequestListItem request = RequestsGrid.Rows[e.RowIndex].DataBoundItem as RequestListItem;
            if (request == null)
            {
                return;
            }

            using (RequestAddOrEditForm form = new RequestAddOrEditForm(request, currentUser))
            {
                if (form.ShowDialog(this) == DialogResult.OK)
                {
                    LoadRequests();
                }
            }
        }
        
        private void RequestsGrid_CellBeginEdit(object sender, DataGridViewCellCancelEventArgs e)
        {
            if (e.RowIndex < 0 || RequestsGrid.Columns[e.ColumnIndex].Name != "colStatus")
            {
                return;
            }

            statusBeforeEdit = Convert.ToString(RequestsGrid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value);
        }

        private void RequestsGrid_CellEndEdit(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || RequestsGrid.Columns[e.ColumnIndex].Name != "colStatus")
            {
                return;
            }

            statusBeforeEdit = null;
        }

        private void RequestsGrid_CellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || RequestsGrid.Columns[e.ColumnIndex].Name != "colStatus")
            {
                return;
            }

            // При первичной привязке данных редактирования не было.
            if (statusBeforeEdit == null)
            {
                return;
            }

            DataGridViewCell cell = RequestsGrid.Rows[e.RowIndex].Cells[e.ColumnIndex];
            string oldStatus = statusBeforeEdit;
            string newStatus = Convert.ToString(cell.Value);

            if (string.Equals(newStatus, oldStatus, StringComparison.Ordinal))
            {
                return;
            }

            if (!IsStatusTransitionAllowed(oldStatus, newStatus))
            {
                cell.Value = oldStatus;
                MessageBox.Show(
                    this,
                    GetStatusTransitionError(oldStatus, newStatus),
                    "Недопустимый статус",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            RequestListItem request = RequestsGrid.Rows[e.RowIndex].DataBoundItem as RequestListItem;
            if (request == null)
            {
                cell.Value = oldStatus;
                return;
            }

            try
            {
                DatabaseHandler.UpdateRequestStatus(request.Id, currentUser.Id, newStatus);

                // Перезагружаем список после завершения текущего события,
                // чтобы обновить колонку исполнителя и не ломать редактирование ячейки.
                statusBeforeEdit = null;
                BeginInvoke(new Action(LoadRequests));
            }
            catch (DatabaseUnavailableException exception)
            {
                cell.Value = oldStatus;
                MessageBox.Show(this, exception.Message, "Ошибка базы данных",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception exception)
            {
                cell.Value = oldStatus;
                System.Diagnostics.Debug.WriteLine(exception);
                MessageBox.Show(this, "Не удалось изменить статус заявки.", "Ошибка",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        /// <summary>
        /// Разрешена только последовательная смена статусов:
        /// «Новая» → «В работе» → «Выполнена».
        /// </summary>
        private static bool IsStatusTransitionAllowed(string oldStatus, string newStatus)
        {
            return (oldStatus == "Новая" && newStatus == "В работе")
                || (oldStatus == "В работе" && newStatus == "Выполнена");
        }

        private static string GetStatusTransitionError(string oldStatus, string newStatus)
        {
            if (newStatus == "Новая")
            {
                return "Заявку нельзя вернуть в статус «Новая».";
            }

            if (oldStatus == "Выполнена")
            {
                return "Заявка уже выполнена, изменить её статус нельзя.";
            }

            if (oldStatus == "Новая" && newStatus == "Выполнена")
            {
                return "Сначала возьмите заявку в работу, затем отметьте её выполненной.";
            }

            return "Недопустимый переход статуса: «" + oldStatus + "» → «" + newStatus + "».";
        }

        /// <summary>
        /// Не показывает стандартное окно ошибки DataGridView. Ошибки привязки
        /// только пишутся в отладочный вывод.
        /// </summary>
        private void RequestsGrid_DataError(object sender, DataGridViewDataErrorEventArgs e)
        {
            e.ThrowException = false;
            System.Diagnostics.Debug.WriteLine(e.Exception);
        }

        private void AddButton_Click(object sender, EventArgs e)
        {
            using (RequestAddOrEditForm form = new RequestAddOrEditForm(null, currentUser))
            {
                if (form.ShowDialog(this) == DialogResult.OK)
                {
                    LoadRequests();
                }
            }
        }

        private void ReportButton_Click(object sender, EventArgs e)
        {
            using (ReportForm form = new ReportForm())
            {
                form.ShowDialog(this);
            }
        }

        /// <summary>
        /// По правому клику выделяет строку под курсором, чтобы меню «Удалить»
        /// относилось к нужной заявке.
        /// </summary>
        private void RequestsGrid_CellMouseDown(object sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right && e.RowIndex >= 0)
            {
                RequestsGrid.ClearSelection();
                RequestsGrid.Rows[e.RowIndex].Selected = true;
                RequestsGrid.CurrentCell = RequestsGrid.Rows[e.RowIndex].Cells[e.ColumnIndex];
            }
        }

        private void DeleteMenuItem_Click(object sender, EventArgs e)
        {
            RequestListItem request = GetSelectedRequest();
            if (request == null)
            {
                return;
            }

            DialogResult confirm = MessageBox.Show(
                this,
                "Удалить заявку №" + request.Id + "?",
                "Удаление заявки",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2);

            if (confirm != DialogResult.Yes)
            {
                return;
            }

            try
            {
                DatabaseHandler.DeleteRequest(request.Id);
                LoadRequests();
            }
            catch (DatabaseUnavailableException exception)
            {
                MessageBox.Show(this, exception.Message, "Ошибка базы данных",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception exception)
            {
                System.Diagnostics.Debug.WriteLine(exception);
                MessageBox.Show(this, "Не удалось удалить заявку.", "Ошибка",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private RequestListItem GetSelectedRequest()
        {
            if (RequestsGrid.CurrentRow == null)
            {
                return null;
            }

            return RequestsGrid.CurrentRow.DataBoundItem as RequestListItem;
        }
    }
}

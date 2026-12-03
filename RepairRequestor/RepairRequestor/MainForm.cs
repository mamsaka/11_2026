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

        public MainForm(UserSession user)
        {
            currentUser = user ?? throw new ArgumentNullException(nameof(user));

            InitializeComponent();

            bool isAdministrator = currentUser.Role == UserRole.Administrator;
            bool isSpecialist = currentUser.Role == UserRole.Specialist;
            bool isEmployee = currentUser.Role == UserRole.Employee;

            // Администратор только просматривает заявки и работает с отчётами и копиями БД.
            if (isAdministrator)
            {
                ReserveCopyButton.Visible = true;
                RestoreButton.Visible = true;
                ReportButton.Visible = true;
                UsersButton.Visible = true;
            }

            // Специалист меняет статус только кнопками действий.
            if (isSpecialist)
            {
                TakeInWorkButton.Visible = true;
                CompleteButton.Visible = true;
                RequestsGrid.SelectionChanged += RequestsGrid_SelectionChanged;
            }

            // Создавать и удалять заявки может только сотрудник (свои заявки).
            AddButton.Visible = isEmployee;
            DeleteMenuItem.Visible = isEmployee;
            if (!isEmployee)
            {
                RequestsGrid.ContextMenuStrip = null;
            }

            // Редактирование по двойному клику — только сотрудник.
            if (!isEmployee)
            {
                RequestsGrid.CellDoubleClick -= RequestsGrid_CellDoubleClick;
            }

            UserInfoLabel.Text = currentUser.FullName;
            RoleLabel.Text = "Роль: " + currentUser.RoleDisplayName;

            LoadRequests();
            InitializeSearchAndFilter();
            UpdateSpecialistButtons();
        }

        private void LoadRequests()
        {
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

            UpdateSpecialistButtons();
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
            if (e.RowIndex < 0 || currentUser.Role != UserRole.Employee)
            {
                return;
            }

            RequestListItem request = RequestsGrid.Rows[e.RowIndex].DataBoundItem as RequestListItem;
            if (request == null)
            {
                return;
            }

            if (request.StatusName == RequestStatus.Completed)
            {
                MessageBox.Show(
                    this,
                    "Выполненную заявку редактировать нельзя.",
                    "Редактирование заявки",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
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

        /// <summary>
        /// Обновляет доступность кнопок специалиста по выбранной заявке.
        /// </summary>
        private void UpdateSpecialistButtons()
        {
            if (currentUser.Role != UserRole.Specialist)
            {
                return;
            }

            RequestListItem request = GetSelectedRequest();

            bool canTake = request != null
                && request.StatusName != RequestStatus.Completed
                && !(request.StatusName == RequestStatus.InProgress
                     && request.SpecialistId == currentUser.Id);

            bool canComplete = request != null
                && request.StatusName == RequestStatus.InProgress
                && request.SpecialistId == currentUser.Id;

            TakeInWorkButton.Enabled = canTake;
            CompleteButton.Enabled = canComplete;
        }

        private void RequestsGrid_SelectionChanged(object sender, EventArgs e)
        {
            UpdateSpecialistButtons();
        }

        private void TakeInWorkButton_Click(object sender, EventArgs e)
        {
            RequestListItem request = GetSelectedRequest();
            if (request == null)
            {
                return;
            }

            try
            {
                DatabaseHandler.TakeRequestInWork(request.Id, currentUser.Id);
                LoadRequests();
            }
            catch (BusinessRuleException exception)
            {
                MessageBox.Show(this, exception.Message, "Действие недоступно",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (DatabaseUnavailableException exception)
            {
                MessageBox.Show(this, exception.Message, "Ошибка базы данных",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception exception)
            {
                System.Diagnostics.Debug.WriteLine(exception);
                MessageBox.Show(this, "Не удалось взять заявку в работу.", "Ошибка",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void CompleteButton_Click(object sender, EventArgs e)
        {
            RequestListItem request = GetSelectedRequest();
            if (request == null)
            {
                return;
            }

            DialogResult confirm = MessageBox.Show(
                this,
                "Завершить заявку №" + request.Id + "?",
                "Завершение заявки",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2);

            if (confirm != DialogResult.Yes)
            {
                return;
            }

            try
            {
                DatabaseHandler.CompleteRequest(request.Id, currentUser.Id);
                LoadRequests();
            }
            catch (BusinessRuleException exception)
            {
                MessageBox.Show(this, exception.Message, "Действие недоступно",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (DatabaseUnavailableException exception)
            {
                MessageBox.Show(this, exception.Message, "Ошибка базы данных",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception exception)
            {
                System.Diagnostics.Debug.WriteLine(exception);
                MessageBox.Show(this, "Не удалось завершить заявку.", "Ошибка",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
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

        private void UsersButton_Click(object sender, EventArgs e)
        {
            using (UsersForm form = new UsersForm())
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
            if (currentUser.Role != UserRole.Employee)
            {
                return;
            }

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
                DatabaseHandler.DeleteRequest(request.Id, currentUser.Id);
                LoadRequests();
            }
            catch (BusinessRuleException exception)
            {
                MessageBox.Show(this, exception.Message, "Действие недоступно",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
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

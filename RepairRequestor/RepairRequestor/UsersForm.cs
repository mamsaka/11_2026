using RepairRequestor.services;
using System;
using System.Drawing;
using System.Windows.Forms;

namespace RepairRequestor
{
    /// <summary>
    /// Экран администратора: подтверждение, блокировка и отклонение учётных записей.
    /// </summary>
    public sealed class UsersForm : Form
    {
        private readonly DataGridView usersGrid;
        private readonly Button confirmButton;
        private readonly Button rejectButton;
        private readonly Button blockButton;
        private readonly Label hintLabel;

        public UsersForm()
        {
            Text = "Пользователи";
            ClientSize = new Size(760, 460);
            MinimumSize = new Size(760, 460);
            StartPosition = FormStartPosition.CenterParent;

            hintLabel = new Label
            {
                Location = new Point(12, 12),
                Size = new Size(736, 32),
                Text = "Новые регистрации ожидают подтверждения. Отклонить можно только неподтверждённую заявку."
            };

            usersGrid = new DataGridView
            {
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                BackgroundColor = SystemColors.Window,
                Location = new Point(12, 50),
                MultiSelect = false,
                ReadOnly = true,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                Size = new Size(736, 340)
            };

            usersGrid.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = "FullName",
                HeaderText = "ФИО",
                FillWeight = 150F
            });
            usersGrid.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = "RoleName",
                HeaderText = "Роль",
                FillWeight = 80F
            });
            usersGrid.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = "Login",
                HeaderText = "Логин",
                FillWeight = 80F
            });
            usersGrid.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = "Details",
                HeaderText = "Должность / специализация",
                FillWeight = 120F
            });
            usersGrid.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = "StateName",
                HeaderText = "Состояние",
                FillWeight = 100F
            });

            usersGrid.SelectionChanged += UsersGrid_SelectionChanged;

            confirmButton = new Button
            {
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left,
                Location = new Point(12, 406),
                Size = new Size(170, 34),
                Text = "Подтвердить",
                UseVisualStyleBackColor = true
            };
            confirmButton.Click += ConfirmButton_Click;

            rejectButton = new Button
            {
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left,
                Location = new Point(192, 406),
                Size = new Size(170, 34),
                Text = "Отклонить",
                UseVisualStyleBackColor = true
            };
            rejectButton.Click += RejectButton_Click;

            blockButton = new Button
            {
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left,
                Location = new Point(372, 406),
                Size = new Size(170, 34),
                Text = "Заблокировать",
                UseVisualStyleBackColor = true
            };
            blockButton.Click += BlockButton_Click;

            Button refreshButton = new Button
            {
                Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
                Location = new Point(562, 406),
                Size = new Size(90, 34),
                Text = "Обновить",
                UseVisualStyleBackColor = true
            };
            refreshButton.Click += RefreshButton_Click;

            Button closeButton = new Button
            {
                Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
                DialogResult = DialogResult.OK,
                Location = new Point(658, 406),
                Size = new Size(90, 34),
                Text = "Закрыть",
                UseVisualStyleBackColor = true
            };

            Controls.Add(hintLabel);
            Controls.Add(usersGrid);
            Controls.Add(confirmButton);
            Controls.Add(rejectButton);
            Controls.Add(blockButton);
            Controls.Add(refreshButton);
            Controls.Add(closeButton);

            CancelButton = closeButton;

            LoadUsers();
        }

        private void LoadUsers()
        {
            try
            {
                usersGrid.DataSource = DatabaseHandler.GetUsers();
            }
            catch (DatabaseUnavailableException exception)
            {
                MessageBox.Show(this, exception.Message, "Ошибка базы данных",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception exception)
            {
                System.Diagnostics.Debug.WriteLine(exception);
                MessageBox.Show(this, "Не удалось загрузить список пользователей.", "Ошибка",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            UpdateButtons();
        }

        private UserListItem SelectedUser
        {
            get
            {
                if (usersGrid.SelectedRows.Count == 0)
                {
                    return null;
                }

                return usersGrid.SelectedRows[0].DataBoundItem as UserListItem;
            }
        }

        private void UsersGrid_SelectionChanged(object sender, EventArgs e)
        {
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            UserListItem user = SelectedUser;

            bool isManaged = user != null && user.Role != UserRole.Administrator;
            confirmButton.Enabled = isManaged && !user.IsActive;
            rejectButton.Enabled = isManaged && !user.IsActive;
            blockButton.Enabled = isManaged && user.IsActive;
        }

        private void ConfirmButton_Click(object sender, EventArgs e)
        {
            UserListItem user = SelectedUser;
            if (user == null)
            {
                return;
            }

            ChangeActive(user, true, "Подтвердить регистрацию пользователя «" + user.FullName + "»?");
        }

        private void BlockButton_Click(object sender, EventArgs e)
        {
            UserListItem user = SelectedUser;
            if (user == null)
            {
                return;
            }

            ChangeActive(user, false,
                "Заблокировать пользователя «" + user.FullName + "»?" + Environment.NewLine +
                "Он не сможет войти в приложение.");
        }

        private void ChangeActive(UserListItem user, bool active, string question)
        {
            if (MessageBox.Show(this, question, "Пользователи",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            {
                return;
            }

            try
            {
                DatabaseHandler.SetUserActive(user.Role, user.Id, active);
                LoadUsers();
            }
            catch (BusinessRuleException exception)
            {
                MessageBox.Show(this, exception.Message, "Пользователи",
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
                MessageBox.Show(this, "Не удалось изменить учётную запись.", "Ошибка",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void RejectButton_Click(object sender, EventArgs e)
        {
            UserListItem user = SelectedUser;
            if (user == null)
            {
                return;
            }

            if (MessageBox.Show(this,
                    "Отклонить регистрацию пользователя «" + user.FullName + "»?" + Environment.NewLine +
                    "Запись будет удалена без возможности восстановления.",
                    "Пользователи", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            {
                return;
            }

            try
            {
                DatabaseHandler.RejectUser(user.Role, user.Id);
                LoadUsers();
            }
            catch (BusinessRuleException exception)
            {
                MessageBox.Show(this, exception.Message, "Пользователи",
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
                MessageBox.Show(this, "Не удалось отклонить регистрацию.", "Ошибка",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void RefreshButton_Click(object sender, EventArgs e)
        {
            LoadUsers();
        }
    }
}

using RepairRequestor.services;
using System;
using System.Drawing;
using System.Windows.Forms;

namespace RepairRequestor
{
    /// <summary>
    /// Первичная настройка: создание администратора при пустой базе.
    /// Без учётной записи администратора подтверждать регистрации некому.
    /// </summary>
    public sealed class AdminSetupForm : Form
    {
        private readonly TextBox fullNameInput;
        private readonly TextBox loginInput;
        private readonly TextBox passwordInput;
        private readonly TextBox passwordRepeatInput;
        private readonly Button createButton;

        public AdminSetupForm()
        {
            Text = "Первичная настройка";
            ClientSize = new Size(420, 300);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;

            Label hintLabel = new Label
            {
                Location = new Point(20, 15),
                Size = new Size(380, 40),
                Text = "В базе ещё нет пользователей. Создайте учётную запись администратора."
            };

            Label fullNameLabel = new Label
            {
                AutoSize = true,
                Location = new Point(20, 62),
                Text = "ФИО:"
            };
            fullNameInput = new TextBox
            {
                Location = new Point(20, 82),
                MaxLength = 150,
                Size = new Size(380, 24)
            };

            Label loginLabel = new Label
            {
                AutoSize = true,
                Location = new Point(20, 114),
                Text = "Логин:"
            };
            loginInput = new TextBox
            {
                Location = new Point(20, 134),
                MaxLength = AuthService.MaxLoginLength,
                Size = new Size(380, 24)
            };

            Label passwordLabel = new Label
            {
                AutoSize = true,
                Location = new Point(20, 166),
                Text = "Пароль:"
            };
            passwordInput = new TextBox
            {
                Location = new Point(20, 186),
                MaxLength = AuthService.MaxPasswordLength,
                Size = new Size(180, 24),
                UseSystemPasswordChar = true
            };

            Label passwordRepeatLabel = new Label
            {
                AutoSize = true,
                Location = new Point(220, 166),
                Text = "Повтор пароля:"
            };
            passwordRepeatInput = new TextBox
            {
                Location = new Point(220, 186),
                MaxLength = AuthService.MaxPasswordLength,
                Size = new Size(180, 24),
                UseSystemPasswordChar = true
            };

            createButton = new Button
            {
                Location = new Point(20, 230),
                Size = new Size(380, 34),
                Text = "Создать администратора",
                UseVisualStyleBackColor = true
            };
            createButton.Click += CreateButton_Click;

            Controls.Add(hintLabel);
            Controls.Add(fullNameLabel);
            Controls.Add(fullNameInput);
            Controls.Add(loginLabel);
            Controls.Add(loginInput);
            Controls.Add(passwordLabel);
            Controls.Add(passwordInput);
            Controls.Add(passwordRepeatLabel);
            Controls.Add(passwordRepeatInput);
            Controls.Add(createButton);

            AcceptButton = createButton;
        }

        private void CreateButton_Click(object sender, EventArgs e)
        {
            string fullName = fullNameInput.Text.Trim();
            string login = loginInput.Text.Trim();
            string password = passwordInput.Text;
            string passwordRepeat = passwordRepeatInput.Text;

            if (fullName.Length == 0)
            {
                ShowWarning("Введите ФИО.", fullNameInput);
                return;
            }

            if (login.Length < AuthService.MinLoginLength)
            {
                ShowWarning("Логин должен содержать не менее " + AuthService.MinLoginLength + " символов.", loginInput);
                return;
            }

            if (password.Length == 0)
            {
                ShowWarning("Введите пароль.", passwordInput);
                return;
            }

            if (!string.Equals(password, passwordRepeat, StringComparison.Ordinal))
            {
                ShowWarning("Пароли не совпадают.", passwordRepeatInput);
                return;
            }

            createButton.Enabled = false;

            try
            {
                DatabaseHandler.CreateAdmin(fullName, login, password);
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (BusinessRuleException exception)
            {
                MessageBox.Show(this, exception.Message, "Первичная настройка",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                loginInput.Focus();
            }
            catch (DatabaseUnavailableException exception)
            {
                MessageBox.Show(this, exception.Message, "Ошибка базы данных",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                DialogResult = DialogResult.Cancel;
                Close();
            }
            catch (Exception exception)
            {
                System.Diagnostics.Debug.WriteLine(exception);
                MessageBox.Show(this, "Не удалось создать администратора.", "Ошибка",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                createButton.Enabled = true;
            }
        }

        private void ShowWarning(string message, TextBox focusControl)
        {
            MessageBox.Show(this, message, "Первичная настройка",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            focusControl.Focus();
        }
    }
}

using RepairRequestor.services;
using System;
using System.Drawing;
using System.Windows.Forms;

namespace RepairRequestor
{
    /// <summary>
    /// Саморегистрация сотрудника или специалиста.
    /// Созданная учётная запись ждёт подтверждения администратора.
    /// </summary>
    public sealed class RegisterForm : Form
    {
        private readonly ComboBox roleCombo;
        private readonly TextBox fullNameInput;
        private readonly TextBox loginInput;
        private readonly TextBox passwordInput;
        private readonly TextBox passwordRepeatInput;
        private readonly Label positionLabel;
        private readonly TextBox positionInput;
        private readonly Label departmentLabel;
        private readonly TextBox departmentInput;
        private readonly Label specializationLabel;
        private readonly TextBox specializationInput;
        private readonly Button registerButton;

        public RegisterForm()
        {
            Text = "Регистрация";
            ClientSize = new Size(440, 430);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;

            Label hintLabel = new Label
            {
                Location = new Point(20, 12),
                Size = new Size(400, 32),
                Text = "Заявка на регистрацию будет отправлена администратору на подтверждение."
            };

            Label roleLabel = new Label
            {
                AutoSize = true,
                Location = new Point(20, 50),
                Text = "Роль:"
            };
            roleCombo = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(20, 70),
                Size = new Size(400, 24)
            };
            roleCombo.Items.Add("Сотрудник");
            roleCombo.Items.Add("Специалист");
            roleCombo.SelectedIndex = 0;
            roleCombo.SelectedIndexChanged += RoleCombo_SelectedIndexChanged;

            Label fullNameLabel = new Label
            {
                AutoSize = true,
                Location = new Point(20, 102),
                Text = "ФИО:"
            };
            fullNameInput = new TextBox
            {
                Location = new Point(20, 122),
                MaxLength = 150,
                Size = new Size(400, 24)
            };

            Label loginLabel = new Label
            {
                AutoSize = true,
                Location = new Point(20, 154),
                Text = "Логин:"
            };
            loginInput = new TextBox
            {
                Location = new Point(20, 174),
                MaxLength = AuthService.MaxLoginLength,
                Size = new Size(400, 24)
            };

            Label passwordLabel = new Label
            {
                AutoSize = true,
                Location = new Point(20, 206),
                Text = "Пароль:"
            };
            passwordInput = new TextBox
            {
                Location = new Point(20, 226),
                MaxLength = AuthService.MaxPasswordLength,
                Size = new Size(190, 24),
                UseSystemPasswordChar = true
            };

            Label passwordRepeatLabel = new Label
            {
                AutoSize = true,
                Location = new Point(230, 206),
                Text = "Повтор пароля:"
            };
            passwordRepeatInput = new TextBox
            {
                Location = new Point(230, 226),
                MaxLength = AuthService.MaxPasswordLength,
                Size = new Size(190, 24),
                UseSystemPasswordChar = true
            };

            positionLabel = new Label
            {
                AutoSize = true,
                Location = new Point(20, 258),
                Text = "Должность:"
            };
            positionInput = new TextBox
            {
                Location = new Point(20, 278),
                MaxLength = 100,
                Size = new Size(190, 24)
            };

            departmentLabel = new Label
            {
                AutoSize = true,
                Location = new Point(230, 258),
                Text = "Отдел:"
            };
            departmentInput = new TextBox
            {
                Location = new Point(230, 278),
                MaxLength = 100,
                Size = new Size(190, 24)
            };

            specializationLabel = new Label
            {
                AutoSize = true,
                Location = new Point(20, 258),
                Text = "Специализация:"
            };
            specializationInput = new TextBox
            {
                Location = new Point(20, 278),
                MaxLength = 150,
                Size = new Size(400, 24)
            };

            registerButton = new Button
            {
                Location = new Point(20, 340),
                Size = new Size(400, 34),
                Text = "Зарегистрироваться",
                UseVisualStyleBackColor = true
            };
            registerButton.Click += RegisterButton_Click;

            Button cancelButton = new Button
            {
                DialogResult = DialogResult.Cancel,
                Location = new Point(20, 382),
                Size = new Size(400, 30),
                Text = "Отмена",
                UseVisualStyleBackColor = true
            };

            Controls.Add(hintLabel);
            Controls.Add(roleLabel);
            Controls.Add(roleCombo);
            Controls.Add(fullNameLabel);
            Controls.Add(fullNameInput);
            Controls.Add(loginLabel);
            Controls.Add(loginInput);
            Controls.Add(passwordLabel);
            Controls.Add(passwordInput);
            Controls.Add(passwordRepeatLabel);
            Controls.Add(passwordRepeatInput);
            Controls.Add(positionLabel);
            Controls.Add(positionInput);
            Controls.Add(departmentLabel);
            Controls.Add(departmentInput);
            Controls.Add(specializationLabel);
            Controls.Add(specializationInput);
            Controls.Add(registerButton);
            Controls.Add(cancelButton);

            AcceptButton = registerButton;
            CancelButton = cancelButton;

            RoleCombo_SelectedIndexChanged(null, EventArgs.Empty);
        }

        private bool IsSpecialist
        {
            get { return roleCombo.SelectedIndex == 1; }
        }

        private void RoleCombo_SelectedIndexChanged(object sender, EventArgs e)
        {
            bool specialist = IsSpecialist;

            positionLabel.Visible = !specialist;
            positionInput.Visible = !specialist;
            departmentLabel.Visible = !specialist;
            departmentInput.Visible = !specialist;
            specializationLabel.Visible = specialist;
            specializationInput.Visible = specialist;
        }

        private void RegisterButton_Click(object sender, EventArgs e)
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

            registerButton.Enabled = false;

            try
            {
                if (IsSpecialist)
                {
                    DatabaseHandler.RegisterSpecialist(
                        fullName,
                        specializationInput.Text,
                        login,
                        password);
                }
                else
                {
                    DatabaseHandler.RegisterEmployee(
                        fullName,
                        positionInput.Text,
                        departmentInput.Text,
                        login,
                        password);
                }

                MessageBox.Show(this,
                    "Регистрация отправлена. Администратор должен подтвердить учётную запись.",
                    "Готово", MessageBoxButtons.OK, MessageBoxIcon.Information);

                DialogResult = DialogResult.OK;
                Close();
            }
            catch (BusinessRuleException exception)
            {
                MessageBox.Show(this, exception.Message, "Регистрация",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                loginInput.Focus();
            }
            catch (DatabaseUnavailableException exception)
            {
                MessageBox.Show(this, exception.Message, "Ошибка базы данных",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception exception)
            {
                System.Diagnostics.Debug.WriteLine(exception);
                MessageBox.Show(this, "Не удалось зарегистрировать пользователя.", "Ошибка",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                registerButton.Enabled = true;
            }
        }

        private void ShowWarning(string message, TextBox focusControl)
        {
            MessageBox.Show(this, message, "Регистрация",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            focusControl.Focus();
        }
    }
}

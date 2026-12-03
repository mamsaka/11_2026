using RepairRequestor.services;
using System;
using System.Windows.Forms;

namespace RepairRequestor
{
    internal static class Program
    {
        /// <summary>
        /// Главная точка входа для приложения.
        /// </summary>
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            if (!EnsureFirstAdministrator())
            {
                return;
            }

            Application.Run(new Form1());
        }

        /// <summary>
        /// При пустой базе предлагает создать первого администратора.
        /// Возвращает false, если настройка отменена пользователем.
        /// </summary>
        private static bool EnsureFirstAdministrator()
        {
            try
            {
                if (!DatabaseHandler.DatabaseExists() || DatabaseHandler.HasAnyUser())
                {
                    return true;
                }
            }
            catch (DatabaseUnavailableException exception)
            {
                MessageBox.Show(exception.Message, "Ошибка базы данных",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return true;
            }
            catch (Exception exception)
            {
                System.Diagnostics.Debug.WriteLine(exception);
                return true;
            }

            using (AdminSetupForm setupForm = new AdminSetupForm())
            {
                return setupForm.ShowDialog() == DialogResult.OK;
            }
        }
    }
}

using RepairRequestor.services;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace RepairRequestor
{
    /// <summary>
    /// Отчёт по количеству заявок в разрезе статусов.
    /// Данные выводятся в таблице и могут быть экспортированы в CSV.
    /// </summary>
    public sealed class ReportForm : Form
    {
        private readonly DataGridView reportGrid;
        private readonly Label totalLabel;
        private readonly Button exportButton;

        private List<StatusReportItem> reportItems;
        private int totalCount;

        public ReportForm()
        {
            Text = "Отчёт по заявкам";
            ClientSize = new Size(460, 340);
            MinimumSize = new Size(460, 340);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;

            reportGrid = new DataGridView
            {
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                BackgroundColor = SystemColors.Window,
                BorderStyle = BorderStyle.Fixed3D,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
                Location = new Point(12, 12),
                MultiSelect = false,
                ReadOnly = true,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                Size = new Size(436, 220)
            };

            reportGrid.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "Статус",
                Name = "colStatus",
                FillWeight = 60F
            });
            reportGrid.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "Количество",
                Name = "colCount",
                FillWeight = 25F
            });
            reportGrid.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = "Доля",
                Name = "colShare",
                FillWeight = 25F
            });

            totalLabel = new Label
            {
                AutoSize = true,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                Location = new Point(12, 242),
                Text = "Всего заявок: 0"
            };

            exportButton = new Button
            {
                Location = new Point(12, 270),
                Size = new Size(170, 32),
                Text = "Экспорт в CSV",
                UseVisualStyleBackColor = true
            };
            exportButton.Click += ExportButton_Click;

            Button refreshButton = new Button
            {
                Location = new Point(192, 270),
                Size = new Size(100, 32),
                Text = "Обновить",
                UseVisualStyleBackColor = true
            };
            refreshButton.Click += RefreshButton_Click;

            Button closeButton = new Button
            {
                DialogResult = DialogResult.OK,
                Location = new Point(348, 270),
                Size = new Size(100, 32),
                Text = "Закрыть",
                UseVisualStyleBackColor = true
            };

            Controls.Add(reportGrid);
            Controls.Add(totalLabel);
            Controls.Add(exportButton);
            Controls.Add(refreshButton);
            Controls.Add(closeButton);
            CancelButton = closeButton;

            LoadReport();
        }

        private void LoadReport()
        {
            try
            {
                reportItems = DatabaseHandler.GetStatusReport();
                totalCount = 0;

                foreach (StatusReportItem item in reportItems)
                {
                    totalCount += item.Count;
                }

                reportGrid.Rows.Clear();
                foreach (StatusReportItem item in reportItems)
                {
                    reportGrid.Rows.Add(
                        item.StatusName,
                        item.Count,
                        FormatShare(item.Count));
                }

                totalLabel.Text = "Всего заявок: " + totalCount;
                exportButton.Enabled = reportItems.Count > 0;
            }
            catch (DatabaseUnavailableException exception)
            {
                reportGrid.Rows.Clear();
                totalLabel.Text = "Всего заявок: —";
                exportButton.Enabled = false;

                MessageBox.Show(this, exception.Message, "Ошибка базы данных",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception exception)
            {
                reportGrid.Rows.Clear();
                totalLabel.Text = "Всего заявок: —";
                exportButton.Enabled = false;

                System.Diagnostics.Debug.WriteLine(exception);
                MessageBox.Show(this, "Не удалось сформировать отчёт.", "Ошибка",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private string FormatShare(int count)
        {
            if (totalCount <= 0)
            {
                return "0 %";
            }

            double share = 100.0 * count / totalCount;
            return share.ToString("0.#") + " %";
        }

        private void RefreshButton_Click(object sender, EventArgs e)
        {
            LoadReport();
        }

        private void ExportButton_Click(object sender, EventArgs e)
        {
            if (reportItems == null || reportItems.Count == 0)
            {
                MessageBox.Show(this, "Нет данных для экспорта.", "Экспорт отчёта",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using (SaveFileDialog dialog = new SaveFileDialog
            {
                Filter = "CSV (*.csv)|*.csv|Все файлы (*.*)|*.*",
                InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                FileName = "report-statuses-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".csv",
                AddExtension = true,
                DefaultExt = "csv",
                OverwritePrompt = true
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                try
                {
                    StringBuilder csv = new StringBuilder();
                    csv.AppendLine("Статус;Количество;Доля, %");

                    foreach (StatusReportItem item in reportItems)
                    {
                        csv.AppendLine(
                            EscapeCsv(item.StatusName) + ";" +
                            item.Count + ";" +
                            FormatShare(item.Count));
                    }

                    csv.AppendLine("Итого;" + totalCount + ";100 %");

                    // UTF-8 с BOM, чтобы Excel корректно открыл кириллицу.
                    File.WriteAllText(dialog.FileName, csv.ToString(), new UTF8Encoding(true));

                    MessageBox.Show(this,
                        "Отчёт сохранён:" + Environment.NewLine + dialog.FileName,
                        "Готово", MessageBoxButtons.OK, MessageBoxIcon.Information);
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
                    MessageBox.Show(this, "Не удалось экспортировать отчёт.", "Ошибка",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private static string EscapeCsv(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            if (value.IndexOfAny(new[] { ';', '"', '\r', '\n' }) < 0)
            {
                return value;
            }

            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }
    }
}

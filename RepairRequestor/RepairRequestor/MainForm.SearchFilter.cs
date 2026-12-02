using RepairRequestor.services;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace RepairRequestor
{
    /// <summary>
    /// Поиск и фильтрация списка заявок на главной форме.
    /// Элементы управления создаются в коде, чтобы не менять Designer основной формы.
    /// </summary>
    public partial class MainForm
    {
        private const string AllStatusesFilter = "Все статусы";

        private List<RequestListItem> allRequests;
        private List<RequestListItem> filteredRequests;
        private TextBox searchTextBox;
        private ComboBox statusFilterComboBox;
        private Button resetFilterButton;
        private bool rebuildingStatusFilter;

        /// <summary>
        /// Создаёт панель поиска и фильтра по статусу под шапкой формы.
        /// </summary>
        private void InitializeSearchAndFilter()
        {
            HeaderPanel.Height = 108;

            Label searchLabel = new Label
            {
                AutoSize = true,
                Location = new Point(18, 80),
                Text = "Поиск:"
            };

            searchTextBox = new TextBox
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Left,
                Location = new Point(74, 76),
                Width = 240
            };
            searchTextBox.TextChanged += SearchFilter_Changed;

            Label statusLabel = new Label
            {
                AutoSize = true,
                Location = new Point(330, 80),
                Text = "Статус:"
            };

            statusFilterComboBox = new ComboBox
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Left,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(384, 76),
                Width = 110
            };
            statusFilterComboBox.SelectedIndexChanged += SearchFilter_Changed;

            resetFilterButton = new Button
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Left,
                Location = new Point(506, 74),
                Size = new Size(78, 27),
                Text = "Сбросить",
                UseVisualStyleBackColor = true
            };
            resetFilterButton.Click += ResetFilterButton_Click;

            HeaderPanel.Controls.Add(searchLabel);
            HeaderPanel.Controls.Add(searchTextBox);
            HeaderPanel.Controls.Add(statusLabel);
            HeaderPanel.Controls.Add(statusFilterComboBox);
            HeaderPanel.Controls.Add(resetFilterButton);

            RequestsGrid.DataBindingComplete += RequestsGrid_DataBindingComplete;

            allRequests = RequestsGrid.DataSource as List<RequestListItem>;
            RebuildStatusFilter();
            ApplyFilter();
        }

        /// <summary>
        /// Запоминает полный список заявок при каждой загрузке из БД
        /// и повторно применяет текущий фильтр.
        /// </summary>
        private void RequestsGrid_DataBindingComplete(object sender, DataGridViewBindingCompleteEventArgs e)
        {
            List<RequestListItem> source = RequestsGrid.DataSource as List<RequestListItem>;
            if (source == null || ReferenceEquals(source, filteredRequests))
            {
                return;
            }

            allRequests = source;
            RebuildStatusFilter();
            ApplyFilter();
        }

        private void SearchFilter_Changed(object sender, EventArgs e)
        {
            if (rebuildingStatusFilter)
            {
                return;
            }

            ApplyFilter();
        }

        private void ResetFilterButton_Click(object sender, EventArgs e)
        {
            searchTextBox.Clear();

            if (statusFilterComboBox.Items.Count > 0)
            {
                statusFilterComboBox.SelectedIndex = 0;
            }
        }

        /// <summary>
        /// Заполняет фильтр статусов значениями из загруженных заявок.
        /// </summary>
        private void RebuildStatusFilter()
        {
            string selected = statusFilterComboBox.SelectedItem as string;

            rebuildingStatusFilter = true;
            statusFilterComboBox.BeginUpdate();
            try
            {
                statusFilterComboBox.Items.Clear();
                statusFilterComboBox.Items.Add(AllStatusesFilter);

                if (allRequests != null)
                {
                    foreach (RequestListItem request in allRequests)
                    {
                        if (!string.IsNullOrEmpty(request.StatusName) &&
                            !statusFilterComboBox.Items.Contains(request.StatusName))
                        {
                            statusFilterComboBox.Items.Add(request.StatusName);
                        }
                    }
                }

                int index = string.IsNullOrEmpty(selected)
                    ? 0
                    : statusFilterComboBox.Items.IndexOf(selected);

                statusFilterComboBox.SelectedIndex = index >= 0 ? index : 0;
            }
            finally
            {
                statusFilterComboBox.EndUpdate();
                rebuildingStatusFilter = false;
            }
        }

        /// <summary>
        /// Применяет поиск по всем отображаемым полям и фильтр по статусу.
        /// </summary>
        private void ApplyFilter()
        {
            if (allRequests == null || searchTextBox == null || statusFilterComboBox == null)
            {
                return;
            }

            string search = searchTextBox.Text.Trim();
            string status = statusFilterComboBox.SelectedItem as string;
            bool filterByStatus = !string.IsNullOrEmpty(status) && status != AllStatusesFilter;

            List<RequestListItem> filtered = new List<RequestListItem>();
            foreach (RequestListItem request in allRequests)
            {
                if (filterByStatus && !string.Equals(request.StatusName, status, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (MatchesSearch(request, search))
                {
                    filtered.Add(request);
                }
            }

            filteredRequests = filtered;
            RequestsGrid.DataSource = filtered;
        }

        private static bool MatchesSearch(RequestListItem request, string search)
        {
            if (string.IsNullOrEmpty(search))
            {
                return true;
            }

            return Contains(request.Id.ToString(), search)
                || Contains(request.EmployeeName, search)
                || Contains(request.EquipmentTypeName, search)
                || Contains(request.ProblemDescription, search)
                || Contains(request.CreatedAt, search)
                || Contains(request.SpecialistName, search)
                || Contains(request.StatusName, search);
        }

        private static bool Contains(string value, string search)
        {
            return !string.IsNullOrEmpty(value) &&
                   value.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}

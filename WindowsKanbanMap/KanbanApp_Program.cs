using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace KanbanApp
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.SetHighDpiMode(HighDpiMode.SystemAware);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new KanbanForm());
        }
    }

    // --- DATA MODELS ---
    public class TaskItem
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
    }

    public class KanbanBoard
    {
        [JsonProperty("_id")]
        public string Id { get; set; } = "kanban_board_data";

        [JsonProperty("_rev")]
        public string? Rev { get; set; }

        public List<string> ColumnNames { get; set; } = new List<string> { "To Do", "In Progress", "Done" };
        public Dictionary<string, List<TaskItem>> Columns { get; set; } = new Dictionary<string, List<TaskItem>>();

        public void InitializeColumns()
        {
            foreach (var col in ColumnNames)
            {
                if (!Columns.ContainsKey(col))
                {
                    Columns[col] = new List<TaskItem>();
                }
            }
        }
    }

    // --- MAIN INTERFACE ---
    public class KanbanForm : Form
    {
        private KanbanBoard _board = new KanbanBoard();
        private FlowLayoutPanel _boardPanel = null!;
        private TextBox _couchUrlInput = null!;
        private Label _statusLabel = null!;
        
        private readonly HttpClient _httpClient = new HttpClient();
        private readonly string _localSavePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "local_board.json");

        public KanbanForm()
        {
            _board.InitializeColumns();
            InitUI();
            LoadLocal();
        }

        private void InitUI()
        {
            this.Text = "Customizable Kanban Board (CouchDB Sync)";
            this.Size = new Size(1000, 650);
            this.StartPosition = FormStartPosition.CenterScreen;

            // Top Control Panel
            Panel topPanel = new Panel { Dock = DockStyle.Top, Height = 60, BackColor = Color.FromArgb(240, 240, 240) };
            
            Label urlLabel = new Label { Text = "CouchDB URL:", Location = new Point(15, 20), AutoSize = true };
            _couchUrlInput = new TextBox { Text = "http://admin:password@127.0.0.1:5984", Location = new Point(105, 17), Width = 250 };
            
            Button btnSync = new Button { Text = "🔄 Sync with CouchDB", Location = new Point(365, 15), Width = 150, Height = 28, BackColor = Color.LightSkyBlue };
            btnSync.Click += async (s, e) => await SyncWithCouchDB();

            Button btnManageCols = new Button { Text = "⚙️ Custom Columns", Location = new Point(525, 15), Width = 140, Height = 28 };
            btnManageCols.Click += BtnManageCols_Click;

            Button btnLocalSave = new Button { Text = "💾 Save Local", Location = new Point(675, 15), Width = 100, Height = 28 };
            btnLocalSave.Click += (s, e) => SaveLocal();

            _statusLabel = new Label { Text = "Ready local.", Location = new Point(785, 20), Width = 200, ForeColor = Color.DarkGreen };

            topPanel.Controls.AddRange(new Control[] { urlLabel, _couchUrlInput, btnSync, btnManageCols, btnLocalSave, _statusLabel });

            // Main Board Panel
            _boardPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Color.White, WrapContents = false };

            this.Controls.Add(_boardPanel);
            this.Controls.Add(topPanel);

            RenderBoard();
        }

        private void RenderBoard()
        {
            _boardPanel.SuspendLayout();
            _boardPanel.Controls.Clear();

            _board.InitializeColumns();

            foreach (var colName in _board.ColumnNames)
            {
                Panel colPanel = new Panel { Width = 280, Height = _boardPanel.Height - 40, Margin = new Padding(15), BackColor = Color.FromArgb(245, 247, 250) };
                
                // Border/Styling
                colPanel.Paint += (s, e) => {
                    ControlPaint.DrawBorder(e.Graphics, colPanel.ClientRectangle, Color.LightGray, ButtonBorderStyle.Solid);
                };

                // Column Header Label
                Label lblHeader = new Label {
                    Text = colName.ToUpper(),
                    Font = new Font("Segoe UI", 11, FontStyle.Bold),
                    Location = new Point(10, 10),
                    Width = 200,
                    Height = 25
                };
                colPanel.Controls.Add(lblHeader);

                // Add Task Icon Button
                Button btnAddTask = new Button { Text = "➕", Location = new Point(240, 7), Width = 30, Height = 25, FlatStyle = FlatStyle.Flat };
                btnAddTask.FlatAppearance.BorderSize = 0;
                string currentColumn = colName;
                btnAddTask.Click += (s, e) => AddTaskToColumn(currentColumn);
                colPanel.Controls.Add(btnAddTask);

                // Inner List Layout for Cards
                FlowLayoutPanel tasksContainer = new FlowLayoutPanel {
                    Location = new Point(5, 40),
                    Width = 270,
                    Height = colPanel.Height - 50,
                    AutoScroll = true,
                    FlowDirection = FlowDirection.TopDown,
                    WrapContents = false
                };

                // Render tasks inside column
                if (_board.Columns.ContainsKey(colName))
                {
                    foreach (var task in _board.Columns[colName])
                    {
                        Panel card = new Panel { Width = 240, Height = 75, Margin = new Padding(5), BackColor = Color.White };
                        card.Paint += (s, e) => ControlPaint.DrawBorder(e.Graphics, card.ClientRectangle, Color.FromArgb(220,220,220), ButtonBorderStyle.Solid);

                        Label titleLabel = new Label { Text = task.Title, Font = new Font("Segoe UI", 9, FontStyle.Bold), Location = new Point(8, 8), Width = 220, Height = 18 };
                        Label descLabel = new Label { Text = task.Description, Font = new Font("Segoe UI", 8), ForeColor = Color.Gray, Location = new Point(8, 26), Width = 220, Height = 20 };
                        
                        // Action: Move Task
                        ComboBox cmbMove = new ComboBox { Location = new Point(8, 48), Width = 150, DropDownStyle = ComboBoxStyle.DropDownList, Font = new Font("Segoe UI", 7) };
                        foreach (var targetCol in _board.ColumnNames) cmbMove.Items.Add(targetCol);
                        cmbMove.SelectedItem = colName;
                        cmbMove.SelectedIndexChanged += (s, e) => {
                            string target = cmbMove.SelectedItem.ToString()!;
                            if (target != currentColumn)
                            {
                                _board.Columns[currentColumn].Remove(task);
                                _board.Columns[target].Add(task);
                                RenderBoard();
                            }
                        };

                        // Action: Delete Task
                        Button btnDelTask = new Button { Text = "🗑️", Location = new Point(205, 46), Width = 28, Height = 20, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 7) };
                        btnDelTask.Click += (s, e) => {
                            _board.Columns[currentColumn].Remove(task);
                            RenderBoard();
                        };

                        card.Controls.AddRange(new Control[] { titleLabel, descLabel, cmbMove, btnDelTask });
                        tasksContainer.Controls.Add(card);
                    }
                }

                colPanel.Controls.Add(tasksContainer);
                _boardPanel.Controls.Add(colPanel);
            }

            _boardPanel.ResumeLayout();
        }

        private void AddTaskToColumn(string columnName)
        {
            using (Form inputForm = new Form { Text = $"New Task for {columnName}", Size = new Size(320, 220), StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false })
            {
                Label lblT = new Label { Text = "Title:", Location = new Point(15, 15), AutoSize = true };
                TextBox txtT = new TextBox { Location = new Point(15, 35), Width = 270 };
                Label lblD = new Label { Text = "Description:", Location = new Point(15, 70), AutoSize = true };
                TextBox txtD = new TextBox { Location = new Point(15, 90), Width = 270 };
                Button btnOk = new Button { Text = "Add Task", Location = new Point(185, 140), Width = 100, DialogResult = DialogResult.OK };

                inputForm.Controls.AddRange(new Control[] { lblT, txtT, lblD, txtD, btnOk });
                inputForm.AcceptButton = btnOk;

                if (inputForm.ShowDialog() == DialogResult.OK && !string.IsNullOrWhiteSpace(txtT.Text))
                {
                    _board.Columns[columnName].Add(new TaskItem { Title = txtT.Text, Description = txtD.Text });
                    RenderBoard();
                }
            }
        }

        private void BtnManageCols_Click(object? sender, EventArgs e)
        {
            using (Form configForm = new Form { Text = "Configure Board Columns", Size = new Size(350, 400), StartPosition = FormStartPosition.CenterParent })
            {
                ListBox box = new ListBox { Location = new Point(15, 15), Width = 200, Height = 280 };
                foreach (var col in _board.ColumnNames) box.Items.Add(col);

                TextBox txtNew = new TextBox { Location = new Point(15, 310), Width = 200 };
                Button btnAdd = new Button { Text = "Add", Location = new Point(225, 308), Width = 80 };
                btnAdd.Click += (s, ev) => {
                    if (!string.IsNullOrWhiteSpace(txtNew.Text) && !_board.ColumnNames.Contains(txtNew.Text.Trim())) {
                        box.Items.Add(txtNew.Text.Trim());
                        txtNew.Clear();
                    }
                };

                Button btnRem = new Button { Text = "Remove", Location = new Point(225, 15), Width = 80 };
                btnRem.Click += (s, ev) => {
                    if (box.SelectedIndex != -1) box.Items.RemoveAt(box.SelectedIndex);
                };

                Button btnSave = new Button { Text = "Apply Changes", Location = new Point(225, 250), Width = 100, Height = 40, DialogResult = DialogResult.OK };
                configForm.Controls.AddRange(new Control[] { box, txtNew, btnAdd, btnRem, btnSave });

                if (configForm.ShowDialog() == DialogResult.OK)
                {
                    List<string> workingCols = new List<string>();
                    foreach (var item in box.Items) workingCols.Add(item.ToString()!);

                    if (workingCols.Count > 0)
                    {
                        _board.ColumnNames = workingCols;
                        RenderBoard();
                    }
                }
            }
        }

        // --- LOCAL BACKUP PERSISTENCE ---
        private void SaveLocal()
        {
            try
            {
                string json = JsonConvert.SerializeObject(_board, Formatting.Indented);
                File.WriteAllText(_localSavePath, json);
                SetStatus("Saved locally.", Color.DarkGreen);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed local save: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void LoadLocal()
        {
            if (File.Exists(_localSavePath))
            {
                try
                {
                    string json = File.ReadAllText(_localSavePath);
                    var loaded = JsonConvert.DeserializeObject<KanbanBoard>(json);
                    if (loaded != null)
                    {
                        _board = loaded;
                        RenderBoard();
                    }
                }
                catch { /* Quiet fallback to default if malformed */ }
            }
        }

        // --- COUCHDB SYNCHRONIZATION ---
        private async Task SyncWithCouchDB()
        {
            SetStatus("Synchronizing...", Color.OrangeRed);
            string baseUri = _couchUrlInput.Text.Trim().TrimEnd('/');
            string dbUri = $"{baseUri}/boards";
            string docUri = $"{dbUri}/kanban_board_data";

            try
            {
                // 1. Ensure the 'boards' database exists
                var checkDbReq = new HttpRequestMessage(HttpMethod.Get, dbUri);
                var checkDbRes = await _httpClient.SendAsync(checkDbReq);
                
                if (checkDbRes.StatusCode == System.Net.HttpStatusCode.NotFound)
                {
                    var createDbReq = new HttpRequestMessage(HttpMethod.Put, dbUri);
                    var createDbRes = await _httpClient.SendAsync(createDbReq);
                    if (!createDbRes.IsSuccessStatusCode)
                    {
                        throw new Exception($"Could not create database 'boards'. Status: {createDbRes.StatusCode}");
                    }
                }

                // 2. Fetch remote document to see if it exists and find current revision (_rev)
                var fetchDocReq = new HttpRequestMessage(HttpMethod.Get, docUri);
                var fetchDocRes = await _httpClient.SendAsync(fetchDocReq);

                if (fetchDocRes.IsSuccessStatusCode)
                {
                    string remoteJson = await fetchDocRes.Content.ReadAsStringAsync();
                    var remoteObj = JsonConvert.DeserializeObject<KanbanBoard>(remoteJson);
                    
                    if (remoteObj != null)
                    {
                        // Conflict strategy: Remote wins tasks and setup, update our instance rev string
                        _board = remoteObj;
                        SetStatus("Pulled remote copy.", Color.DarkGreen);
                        RenderBoard();
                        SaveLocal(); // Back up remote to local copy
                        return;
                    }
                }

                // 3. Document does not exist remotely, or we have local modifications to push up
                string localJson = JsonConvert.SerializeObject(_board);
                var pushDocReq = new HttpRequestMessage(HttpMethod.Put, docUri)
                {
                    Content = new StringContent(localJson, Encoding.UTF8, "application/json")
                };

                var pushDocRes = await _httpClient.SendAsync(pushDocReq);
                if (pushDocRes.IsSuccessStatusCode)
                {
                    string resJson = await pushDocRes.Content.ReadAsStringAsync();
                    var resObj = JObject.Parse(resJson);
                    _board.Rev = resObj["rev"]?.ToString(); // Store revision for next sync cycle
                    SaveLocal();
                    SetStatus("Pushed local to remote.", Color.DarkGreen);
                }
                else
                {
                    // If it's a conflict (409), fetch latest revision first
                    if (pushDocRes.StatusCode == System.Net.HttpStatusCode.Conflict)
                    {
                        // Request latest revision info
                        var headReq = new HttpRequestMessage(HttpMethod.Head, docUri);
                        var headRes = await _httpClient.SendAsync(headReq);
                        if (headRes.Headers.ETag != null)
                        {
                            _board.Rev = headRes.Headers.ETag.Tag.Trim('"');
                            // Retry saving with the true active revision tag
                            await SyncWithCouchDB();
                            return;
                        }
                    }
                    throw new Exception($"Push failed with status code: {pushDocRes.StatusCode}");
                }
            }
            catch (Exception ex)
            {
                SetStatus("Sync Error.", Color.Red);
                MessageBox.Show($"CouchDB Connection/Sync Failed:\n{ex.Message}\n\nWorking using cached local state.", "CouchDB Sync Info", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void SetStatus(string text, Color color)
        {
            _statusLabel.Text = text;
            _statusLabel.ForeColor = color;
        }
    }
}

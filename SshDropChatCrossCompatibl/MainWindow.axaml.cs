using System;
using System.Collections.ObjectModel;
using System.Threading;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

namespace SshDropChatCrossCompatibl
{
    public partial class MainWindow : Window
    {
        private SshBoxService? _service;
        private CancellationTokenSource? _cts;

        private readonly ObservableCollection<string> _chatMessages = new();
        private readonly ObservableCollection<string> _notes = new();
        private readonly ObservableCollection<string> _sharedFiles = new();
        private readonly ObservableCollection<string> _privateFiles = new();

        public MainWindow()
        {
            InitializeComponent();
            ChatList.ItemsSource = _chatMessages;
            NotesList.ItemsSource = _notes;
            SharedFilesList.ItemsSource = _sharedFiles;
            PrivateFilesList.ItemsSource = _privateFiles;
        }

        private void ConnectBtn_Click(object? sender, RoutedEventArgs e)
        {
            try
            {
                _service?.Dispose();
                _cts?.Cancel();
                _chatMessages.Clear();

                _service = new SshBoxService(
                    HostBox.Text?.Trim() ?? "",
                    22,
                    UserBox.Text?.Trim() ?? "",
                    PassBox.Text ?? ""
                );
                _service.Connect();

                _service.OnChatMessageReceived += msg =>
                {
                    Dispatcher.UIThread.Post(() =>
                    {
                        _chatMessages.Add(msg);
                        ChatList.ScrollIntoView(msg);
                    });
                };

                _cts = new CancellationTokenSource();
                _ = _service.StartChatListenerAsync(_cts.Token);

                MainTabs.IsEnabled = true;
                StatusText.Text = $"Connected as {_service.CurrentUser}";
                StatusText.Foreground = Brushes.Green;

                RefreshNotes();
                RefreshFiles();
            }
            catch (Exception ex)
            {
                StatusText.Text = $"Error: {ex.Message}";
                StatusText.Foreground = Brushes.Red;
            }
        }

        private void SendChat_Click(object? sender, RoutedEventArgs e) => SendChatMessage();

        private void ChatInput_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) SendChatMessage();
        }

        private void SendChatMessage()
        {
            if (_service == null || string.IsNullOrWhiteSpace(ChatInput.Text)) return;
            _service.SendGroupMessage(ChatInput.Text.Trim());
            ChatInput.Clear();
        }

        private void SendNote_Click(object? sender, RoutedEventArgs e)
        {
            if (_service == null || string.IsNullOrWhiteSpace(NoteInput.Text)) return;

            string target = string.IsNullOrWhiteSpace(RecipientBox.Text)
                ? _service.CurrentUser
                : RecipientBox.Text.Trim();

            try
            {
                _service.LeaveMessage(target, NoteInput.Text.Trim());
                NoteInput.Clear();
                StatusText.Text = $"Message dropped in {target}'s box!";
                if (target == _service.CurrentUser) RefreshNotes();
            }
            catch (Exception ex)
            {
                StatusText.Text = $"Drop failed: {ex.Message}";
            }
        }

        private void RefreshNotes_Click(object? sender, RoutedEventArgs e) => RefreshNotes();

        private void RefreshNotes()
        {
            if (_service == null) return;
            _notes.Clear();
            foreach (var msg in _service.ReadMyMessages())
            {
                _notes.Add($"--- {msg.FileName} ---\n{msg.Content}");
            }
        }

        private async void UploadFile_Click(object? sender, RoutedEventArgs e)
        {
            if (_service == null) return;

            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Select file to drop",
                AllowMultiple = false
            });

            if (files.Count > 0)
            {
                string? localPath = files[0].TryGetLocalPath();
                if (!string.IsNullOrEmpty(localPath))
                {
                    string? target = string.IsNullOrWhiteSpace(FileTargetBox.Text) ? null : FileTargetBox.Text.Trim();
                    _service.DropFile(localPath, target);
                    StatusText.Text = "File uploaded!";
                    RefreshFiles();
                }
            }
        }

        private void RefreshFiles_Click(object? sender, RoutedEventArgs e) => RefreshFiles();

        private void RefreshFiles()
        {
            if (_service == null) return;
            _sharedFiles.Clear();
            foreach (var f in _service.ListDropBoxFiles(personalInbox: false))
                _sharedFiles.Add(f);

            _privateFiles.Clear();
            foreach (var f in _service.ListDropBoxFiles(personalInbox: true))
                _privateFiles.Add(f);
        }

        private async void DownloadFile_Click(object? sender, RoutedEventArgs e)
        {
            if (_service == null) return;

            bool isPrivate = PrivateFilesList.SelectedItem != null;
            string? selectedFile = isPrivate
                ? PrivateFilesList.SelectedItem?.ToString()
                : SharedFilesList.SelectedItem?.ToString();

            if (string.IsNullOrEmpty(selectedFile)) return;

            var saveFile = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Save dropped file",
                SuggestedFileName = selectedFile
            });

            if (saveFile != null)
            {
                string? savePath = saveFile.TryGetLocalPath();
                if (!string.IsNullOrEmpty(savePath))
                {
                    _service.DownloadDropBoxFile(selectedFile, savePath, isPrivate);
                    StatusText.Text = $"Downloaded {selectedFile}";
                }
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            _cts?.Cancel();
            _service?.Dispose();
            base.OnClosed(e);
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Renci.SshNet;

namespace SshDropChatCrossCompatibl
{
    public class SshBoxService : IDisposable
    {
        private readonly SshClient _sshClient;
        private readonly SftpClient _sftpClient;
        private readonly string _username;
        private const string BasePath = "/srv/sshbox";

        public event Action<string>? OnChatMessageReceived;
        public string CurrentUser => _username;

        public SshBoxService(string host, int port, string username, string password)
        {
            _username = username;
            var authMethod = new PasswordAuthenticationMethod(username, password);
            var connInfo = new ConnectionInfo(host, port, username, authMethod);

            _sshClient = new SshClient(connInfo);
            _sftpClient = new SftpClient(connInfo);
        }

        public void Connect()
        {
            _sshClient.Connect();
            _sftpClient.Connect();
        }

        public Task StartChatListenerAsync(CancellationToken token)
        {
            return Task.Run(() =>
            {
                using var cmd = _sshClient.CreateCommand($"tail -n 30 -f {BasePath}/chat.log");
                var asyncResult = cmd.BeginExecute();

                using var reader = new StreamReader(cmd.OutputStream, Encoding.UTF8);
                while (!token.IsCancellationRequested && !asyncResult.IsCompleted)
                {
                    var line = reader.ReadLine();
                    if (!string.IsNullOrWhiteSpace(line))
                    {
                        OnChatMessageReceived?.Invoke(line);
                    }
                }
                cmd.CancelAsync();
            }, token);
        }

        public void SendGroupMessage(string message)
        {
            string timestamp = DateTime.Now.ToString("HH:mm");
            string formatted = $"[{timestamp}] {_username}: {message}";
            string escaped = formatted.Replace("'", "'\\''");
            _sshClient.RunCommand($"printf '%s\\n' '{escaped}' >> {BasePath}/chat.log");
        }

        public void LeaveMessage(string targetUser, string messageText)
        {
            string fileName = $"msg_{DateTime.UtcNow:yyyyMMdd_HHmmss}_{_username}.txt";
            string remotePath = $"{BasePath}/inboxes/{targetUser}/{fileName}";

            byte[] data = Encoding.UTF8.GetBytes($"From: {_username}\nTime: {DateTime.Now}\n\n{messageText}");
            using var ms = new MemoryStream(data);
            _sftpClient.UploadFile(ms, remotePath);
        }

        public List<(string FileName, string Content)> ReadMyMessages()
        {
            var messages = new List<(string, string)>();
            string myInbox = $"{BasePath}/inboxes/{_username}";

            foreach (var file in _sftpClient.ListDirectory(myInbox))
            {
                if (file.IsRegularFile && file.Name.StartsWith("msg_"))
                {
                    using var ms = new MemoryStream();
                    _sftpClient.DownloadFile(file.FullName, ms);
                    messages.Add((file.Name, Encoding.UTF8.GetString(ms.ToArray())));
                }
            }
            return messages;
        }

        public void DropFile(string localFilePath, string? targetUser = null)
        {
            string fileName = Path.GetFileName(localFilePath);
            string remoteFolder = string.IsNullOrWhiteSpace(targetUser)
                ? $"{BasePath}/shared_files"
                : $"{BasePath}/inboxes/{targetUser}";

            using var fs = File.OpenRead(localFilePath);
            _sftpClient.UploadFile(fs, $"{remoteFolder}/{fileName}", canOverride: true);
        }

        public List<string> ListDropBoxFiles(bool personalInbox = false)
        {
            var files = new List<string>();
            string folder = personalInbox ? $"{BasePath}/inboxes/{_username}" : $"{BasePath}/shared_files";

            foreach (var file in _sftpClient.ListDirectory(folder))
            {
                if (file.IsRegularFile && !file.Name.StartsWith("msg_"))
                {
                    files.Add(file.Name);
                }
            }
            return files;
        }

        public void DownloadDropBoxFile(string fileName, string localSavePath, bool personalInbox = false)
        {
            string folder = personalInbox ? $"{BasePath}/inboxes/{_username}" : $"{BasePath}/shared_files";
            using var fs = File.Create(localSavePath);
            _sftpClient.DownloadFile($"{folder}/{fileName}", fs);
        }

        public void Dispose()
        {
            if (_sshClient.IsConnected) _sshClient.Disconnect();
            if (_sftpClient.IsConnected) _sftpClient.Disconnect();
            _sshClient.Dispose();
            _sftpClient.Dispose();
        }
    }
}

using Google.Apis.Auth.OAuth2;
using Google.Apis.Drive.v3;
using Google.Apis.Services;
using Google.Apis.Util.Store;
using DriveFile = Google.Apis.Drive.v3.Data.File;

namespace SpreadsheetApp.Services
{
    public class GoogleDriveService
    {
        private static readonly string[] Scopes = { DriveService.Scope.DriveFile };
        private DriveService? _drive;

        private async Task<DriveService> GetDriveAsync()
        {
            if (_drive != null) return _drive;

            Stream stream;
            try
            {
                stream = await FileSystem.OpenAppPackageFileAsync(Path.Combine(AppContext.BaseDirectory, "client_secret.json"));
            }
            catch (Exception)
            {
                throw new InvalidOperationException(
                    "Не знайдено файл client_secret.json. Покладіть його в папку Resources/Raw проєкту та перезбережіть застосунок (див. «Допомога»).");
            }

            using (stream)
            {
                var secrets = GoogleClientSecrets.FromStream(stream).Secrets;
                var store = new FileDataStore(Path.Combine(FileSystem.AppDataDirectory, "gdrive-token"), true);
                var credential = await GoogleWebAuthorizationBroker.AuthorizeAsync(
                    secrets, Scopes, "user", CancellationToken.None, store);

                _drive = new DriveService(new BaseClientService.Initializer
                {
                    HttpClientInitializer = credential,
                    ApplicationName = "SpreadsheetApp"
                });
            }
            return _drive;
        }

        public async Task UploadAsync(string fileName, string content)
        {
            var drive = await GetDriveAsync();

            var list = drive.Files.List();
            list.Q = $"name = '{fileName.Replace("'", "\\'")}' and trashed = false";
            list.Fields = "files(id, name)";
            var existing = (await list.ExecuteAsync()).Files.FirstOrDefault();

            using var data = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(content));
            if (existing == null)
            {
                var create = drive.Files.Create(new DriveFile { Name = fileName }, data, "application/json");
                create.Fields = "id";
                var progress = await create.UploadAsync();
                if (progress.Exception != null) throw progress.Exception;
            }
            else
            {
                var update = drive.Files.Update(new DriveFile(), existing.Id, data, "application/json");
                var progress = await update.UploadAsync();
                if (progress.Exception != null) throw progress.Exception;
            }
        }

        public async Task<List<(string Id, string Name)>> ListAsync()
        {
            var drive = await GetDriveAsync();
            var req = drive.Files.List();
            req.Q = "name contains '.json' and trashed = false";
            req.Fields = "files(id, name)";
            req.PageSize = 100;
            var res = await req.ExecuteAsync();
            return res.Files.Select(f => (f.Id, f.Name)).ToList();
        }

        public async Task<string> DownloadAsync(string fileId)
        {
            var drive = await GetDriveAsync();
            using var ms = new MemoryStream();
            var progress = await drive.Files.Get(fileId).DownloadAsync(ms);
            if (progress.Exception != null) throw progress.Exception;
            return System.Text.Encoding.UTF8.GetString(ms.ToArray());
        }
    }
}

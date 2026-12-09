Running with current directory:
 
 & "C:\Program Files (x86)\dotnet\dotnet.exe" run
 
 
Running with project with directory:

 & "C:\Program Files (x86)\dotnet\dotnet.exe" run --project "C:\path\to\your\project"


If path declared:

dotnet run --project "C:\path\to\your\project"


Creating new project:
& "C:\Program Files (x86)\dotnet\dotnet.exe" new wpf -n SshDropChat


Adding package:
& "C:\Program Files (x86)\dotnet\dotnet.exe" add package SSH.NET
 
========================================================================== 
 
 Adding avalonia:
& "C:\Program Files (x86)\dotnet\dotnet.exe" new install Avalonia.Templates
 
 Starting avalonia project with .net version 10:
& "C:\Program Files (x86)\dotnet\dotnet.exe" new avalonia.app -o SshDropChatCrossCompatibl  -f net10.0

Creating Linux Version on avalonia app:

& "C:\Program Files (x86)\dotnet\dotnet.exe" publish -c Release -r linux-x64 --self-contained true -p:PublishSingleFile=true -o ./publish-linux




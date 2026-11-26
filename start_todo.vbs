Set shell = CreateObject("WScript.Shell")
Set fileSystem = CreateObject("Scripting.FileSystemObject")
root = fileSystem.GetParentFolderName(WScript.ScriptFullName)
dotnet = root & "\.dotnet\dotnet.exe"
If Not fileSystem.FileExists(dotnet) Then dotnet = "dotnet"
target = root & "\TodoDeskWpf\bin\Release\net8.0-windows\TodoDeskWpf.dll"
shell.Run """" & dotnet & """ """ & target & """", 0, False

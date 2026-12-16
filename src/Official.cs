static class Official {
 public const string Repo="sadinrain/ReleaseDesk";
 public static readonly string PublicKey=Load();
 public static readonly Version Version=typeof(Official).Assembly.GetName().Version;
 public static string Label=>Version.ToString(3);
 static string Load(){
 using var stream=typeof(Official).Assembly.GetManifestResourceStream("ReleaseDesk.UpdatePublicKey");
 using var reader=new StreamReader(stream);
 return reader.ReadToEnd().Trim();
 }
}

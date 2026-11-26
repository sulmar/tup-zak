using TupZak.Embedding.Services;
using TupZak.Embedding.Web;

// Domyślnie uruchamia się UI z mapą kampusu: http://localhost:5155.
await WebHost.RunAsync(AppSettings.FromEnvironment());

// Program jest publiczny dla testów projektu.
public partial class Program;

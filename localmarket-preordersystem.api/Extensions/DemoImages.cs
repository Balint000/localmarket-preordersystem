namespace localmarket_preordersystem.api.Extensions;

/// <summary>
/// A SeedDemoData migráció termékei "demo-*.webp" nevű képekre hivatkoznak. A migráció csak az adatbázist éri el,
/// ezért a képfájlokat az API induláskor másolja a képtárba (DemoData/images → ImageStorage:RootPath), ha még
/// nincsenek ott. Meglévő fájlt nem ír felül; a feltöltött képek neve GUID, így ütközés nem lehet.
/// </summary>
public static class DemoImages
{
    public static void CopyMissing(string imageRoot, ILogger logger)
    {
        var source = Path.Combine(AppContext.BaseDirectory, "DemoData", "images");
        if (!Directory.Exists(source)) return;

        var copied = 0;
        foreach (var file in Directory.EnumerateFiles(source, "*.webp"))
        {
            var target = Path.Combine(imageRoot, "demo-" + Path.GetFileName(file));
            if (File.Exists(target)) continue;
            try
            {
                File.Copy(file, target);
                copied++;
            }
            catch (IOException ex)
            {
                logger.LogWarning(ex, "A demó termékkép nem másolható: {File}", target);
            }
            catch (UnauthorizedAccessException ex)
            {
                logger.LogWarning(ex, "A demó termékkép nem másolható: {File}", target);
            }
        }
        if (copied > 0)
            logger.LogInformation("{Count} demó termékkép a képtárba másolva.", copied);
    }
}

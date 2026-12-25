using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Windows;
using System.Runtime.CompilerServices;

// Allgemeine Informationen ﾃｼber eine Assembly werden ﾃｼber die folgenden
// Attribute gesteuert. ﾃ・dern Sie diese Attributwerte, um die Informationen zu ﾃ､ndern,
// die einer Assembly zugeordnet sind.
[assembly: AssemblyTitle("VeilScout")]
[assembly: AssemblyDescription("")]
[assembly: AssemblyConfiguration("")]
[assembly: AssemblyCompany("VeilScout")]
[assembly: AssemblyProduct("VeilScout")]
[assembly: AssemblyCopyright("Copyright ﾂｩ  2026")]
[assembly: AssemblyTrademark("")]
[assembly: AssemblyCulture("")]
[assembly: SupportedOSPlatform("windows")]

// Durch Festlegen von ComVisible auf FALSE werden die Typen in dieser Assembly
// fﾃｼr COM-Komponenten unsichtbar.  Wenn Sie auf einen Typ in dieser Assembly von
// COM aus zugreifen mﾃｼssen, sollten Sie das ComVisible-Attribut fﾃｼr diesen Typ auf "True" festlegen.
[assembly: ComVisible(false)]

//Um mit dem Erstellen lokalisierbarer Anwendungen zu beginnen, legen Sie
//<UICulture>ImCodeVerwendeteKultur</UICulture> in der .csproj-Datei
//in einer <PropertyGroup> fest.  Wenn Sie in den Quelldateien beispielsweise Deutsch
//(Deutschland) verwenden, legen Sie <UICulture> auf \"de-DE\" fest.  Heben Sie dann die Auskommentierung
//des nachstehenden NeutralResourceLanguage-Attributs auf.  Aktualisieren Sie "en-US" in der nachstehenden Zeile,
//sodass es mit der UICulture-Einstellung in der Projektdatei ﾃｼbereinstimmt.

//[assembly: NeutralResourcesLanguage("en-US", UltimateResourceFallbackLocation.Satellite)]

[assembly: ThemeInfo(
    ResourceDictionaryLocation.None, //Speicherort der designspezifischen Ressourcenwﾃｶrterbﾃｼcher
                                     //(wird verwendet, wenn eine Ressource auf der Seite nicht gefunden wird,
                                     // oder in den Anwendungsressourcen-Wﾃｶrterbﾃｼchern nicht gefunden werden kann.)
    ResourceDictionaryLocation.SourceAssembly //Speicherort des generischen Ressourcenwﾃｶrterbuchs
                                              //(wird verwendet, wenn eine Ressource auf der Seite nicht gefunden wird,
                                              // designspezifischen Ressourcenwﾃｶrterbuch nicht gefunden werden kann.)
)]

// Tests
[assembly: InternalsVisibleTo("VeilScout.Tests")]

// Versionsinformationen fﾃｼr eine Assembly bestehen aus den folgenden vier Werten:
//
//      Hauptversion
//      Nebenversion
//      Buildnummer
//      Revision
//
// Sie kﾃｶnnen alle Werte angeben oder Standardwerte fﾃｼr die Build- und Revisionsnummern verwenden,
// indem Sie "*" wie unten gezeigt eingeben:
// [assembly: AssemblyVersion("1.0.*")]
[assembly: AssemblyVersion("9.7.20.0")]
[assembly: AssemblyFileVersion("9.7.20.0")]
[assembly: AssemblyInformationalVersion("9.7.20")]
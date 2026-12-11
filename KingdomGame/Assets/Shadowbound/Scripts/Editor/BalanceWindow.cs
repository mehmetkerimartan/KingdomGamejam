using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Shadowbound
{
    /// <summary>
    /// Shadowbound > Denge botu: GameConfig'teki değerlerle oyunu bota oynatır ve odaların zorluğunu raporlar.
    /// Komut satırı: Unity -batchmode -projectPath . -executeMethod Shadowbound.BalanceWindow.RunFromCommandLine
    /// -balanceRuns 300 -balanceOut rapor.txt
    /// </summary>
    public class BalanceWindow : EditorWindow
    {
        const string ConfigPath = "Assets/Shadowbound/Config/GameConfig.asset";

        GameConfig config;
        int runs = 200;
        int firstSeed;
        bool random = true, novice = true, expert = true;
        string report = "";
        Vector2 scroll;
        GUIStyle reportStyle;

        [MenuItem("Shadowbound/Denge botu")]
        static void Open() => GetWindow<BalanceWindow>("Denge botu");

        void OnEnable()
        {
            if (config == null) config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
        }

        void OnGUI()
        {
            config = (GameConfig)EditorGUILayout.ObjectField("Ayar", config, typeof(GameConfig), false);
            runs = Mathf.Clamp(EditorGUILayout.IntField("Koşu sayısı", runs), 1, 5000);
            firstSeed = EditorGUILayout.IntField(new GUIContent("İlk tohum", "Aynı tohum aynı koşuları üretir; değişikliği kıyaslarken sabit tut."), firstSeed);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel("Bot");
                random = GUILayout.Toggle(random, "Rastgele", "Button");
                novice = GUILayout.Toggle(novice, "Acemi", "Button");
                expert = GUILayout.Toggle(expert, "Usta", "Button");
            }
            EditorGUILayout.HelpBox(
                "Rastgele: rastgele kareye gider. Acemi: en çok düşman kesen kareyi seçer. " +
                "Usta: her hamleyi deneyip düşmanların cevabına bakar. Gerçek oyuncular Acemi ile Usta arasındadır.",
                MessageType.None);

            using (new EditorGUI.DisabledScope(config == null || !(random || novice || expert)))
            {
                if (GUILayout.Button("Çalıştır", GUILayout.Height(28))) report = Build(config, Selected(), runs, firstSeed, interactive: true);
            }

            if (string.IsNullOrEmpty(report)) return;
            if (GUILayout.Button("Raporu kopyala")) EditorGUIUtility.systemCopyBuffer = report;
            scroll = EditorGUILayout.BeginScrollView(scroll);
            reportStyle ??= new GUIStyle(EditorStyles.textArea) { font = Font.CreateDynamicFontFromOSFont("Consolas", 12), wordWrap = false };
            EditorGUILayout.TextArea(report, reportStyle, GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
        }

        BotSkill[] Selected() =>
            new[] { (random, BotSkill.Random), (novice, BotSkill.Novice), (expert, BotSkill.Expert) }
                .Where(s => s.Item1).Select(s => s.Item2).ToArray();

        static string Build(GameConfig config, BotSkill[] skills, int runs, int firstSeed, bool interactive)
        {
            var text = new StringBuilder();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                for (int s = 0; s < skills.Length; s++)
                {
                    BotSkill skill = skills[s];
                    string name = BalanceReport.SkillName(skill);
                    BalanceReport report = BalanceReport.Run(config, skill, runs, firstSeed, i =>
                        !interactive || !EditorUtility.DisplayCancelableProgressBar("Denge botu",
                            $"{name} bot: {i}/{runs}", (s + (float)i / runs) / skills.Length));
                    text.AppendLine(report.ToText());
                }
            }
            finally
            {
                if (interactive) EditorUtility.ClearProgressBar();
            }
            text.AppendLine($"({clock.Elapsed.TotalSeconds:0.0} sn, tohum {firstSeed}–{firstSeed + runs - 1})");
            return text.ToString();
        }

        /// <summary>Toplu çalıştırma: raporu -balanceOut dosyasına yazar ve Unity'yi kapatır.</summary>
        public static void RunFromCommandLine()
        {
            string[] args = Environment.GetCommandLineArgs();
            string Arg(string name, string fallback)
            {
                int i = Array.IndexOf(args, name);
                return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback;
            }

            int exitCode = 0;
            try
            {
                var config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
                int count = int.Parse(Arg("-balanceRuns", "200"));
                int seed = int.Parse(Arg("-balanceSeed", "0"));
                BotSkill[] skills = Arg("-balanceBots", "Random,Novice,Expert").Split(',')
                    .Select(s => (BotSkill)Enum.Parse(typeof(BotSkill), s.Trim())).ToArray();
                string report = Build(config, skills, count, seed, interactive: false);
                File.WriteAllText(Arg("-balanceOut", "BalanceReport.txt"), report, new UTF8Encoding(false));
                Debug.Log(report);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                exitCode = 1;
            }
            EditorApplication.Exit(exitCode);
        }
    }
}

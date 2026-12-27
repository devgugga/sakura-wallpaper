namespace Sakura.Application
{
    public static partial class Ui
    {
        public const string NotesVersion = "0.11.0";
        public static string WhatsNew { get { return Pick(
            "What’s new",
            "Novidades",
            "Novedades",
            "Nouveautés",
            "Neuigkeiten",
            "新機能",
            "更新内容"); } }
        public static string CpuTitle { get { return Pick(
            "Less work across displays",
            "Menos trabalho para a CPU",
            "Menos trabajo para la CPU",
            "Moins de travail pour le processeur",
            "Weniger Arbeit für die CPU",
            "CPU の負荷を軽減",
            "减轻 CPU 负担"); } }
        public static string CpuBody { get { return Pick(
            "Sakura asks the graphics driver to use fewer background threads while keeping your frame rate and resolution.",
            "O Sakura pede ao driver de vídeo que use menos threads em segundo plano e mantém a resolução e os FPS escolhidos.",
            "Sakura pide al controlador gráfico que use menos hilos en segundo plano y conserva la resolución y los FPS elegidos.",
            "Sakura demande au pilote graphique de limiter les tâches de fond et conserve la définition et la cadence choisies.",
            "Sakura fordert weniger Hintergrundthreads vom Grafiktreiber an. Auflösung und Bildrate bleiben wie eingestellt.",
            "グラフィックドライバーにバックグラウンドのスレッド数を抑えるよう要求し、解像度とフレームレートの設定を維持します。",
            "Sakura 请求显卡驱动减少后台线程，保留您选择的分辨率和帧率。"); } }
        public static string WaveTitle { get { return Pick(
            "A cleaner shoreline",
            "Contornos naturais na margem",
            "Una orilla más definida",
            "Des rives plus nettes",
            "Klarere Uferlinien",
            "水際をより自然に",
            "更自然的岸线"); } }
        public static string WaveBody { get { return Pick(
            "Water now follows the shoreline pixel by pixel. Black strips no longer appear around the roots or below distant lights.",
            "A água segue o contorno da margem pixel a pixel. As faixas pretas sumiram das raízes e debaixo das luzes ao longe.",
            "El agua sigue la orilla píxel a píxel. Ya no hay franjas negras entre las raíces ni bajo las luces lejanas.",
            "L’eau épouse la rive au pixel près. Les bandes noires ont disparu près des racines et sous les lumières au loin.",
            "Das Wasser folgt dem Ufer pixelgenau. Die schwarzen Streifen an den Wurzeln und unter fernen Lichtern sind verschwunden.",
            "水面が岸の輪郭に沿うようになり、木の根元や遠くの灯りの下にあった黒い帯が消えました。",
            "水面逐像素贴合岸线，树根周围和远处灯光下的黑条消失了。"); } }
        public static string FlashTitle { get { return Pick(
            "Lightning through the branches",
            "Relâmpagos entre os galhos",
            "Relámpagos entre las ramas",
            "Des éclairs dans les branches",
            "Blitze zwischen den Zweigen",
            "枝の間を照らす稲妻",
            "枝叶间的闪电"); } }
        public static string FlashBody { get { return Pick(
            "In a thunderstorm, the GPU lights each blossom using the wind motion it already has.",
            "Durante a tempestade, a GPU usa o movimento dos galhos ao vento para iluminar cada flor no instante do clarão.",
            "Durante una tormenta, la GPU utiliza el movimiento de las ramas para iluminar cada flor al caer un rayo.",
            "Pendant l’orage, le processeur graphique utilise le mouvement des branches pour éclairer chaque fleur à chaque éclair.",
            "Bei Gewitter nutzt die GPU die Bewegung der Zweige im Wind, um jede Blüte bei einem Blitz zu beleuchten.",
            "雷雨のときは、GPU が風に揺れる枝の動きを利用して、稲妻に照らされる花を一輪ずつ描きます。",
            "雷暴时，GPU 利用树枝随风摆动的数据，在闪电亮起的瞬间照亮每朵花。"); } }
    }
}

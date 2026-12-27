namespace Sakura.Application
{
    public static partial class Ui
    {
        public const string NotesVersion = "0.10.0";
        public static string WhatsNew { get { return Pick(
            "What’s new",
            "Novidades",
            "Novedades",
            "Nouveautés",
            "Neuigkeiten",
            "新機能",
            "更新内容"); } }
        public static string WideTitle { get { return Pick(
            "One landscape, two screens",
            "Uma paisagem, duas telas",
            "Un paisaje, dos pantallas",
            "Un paysage, deux écrans",
            "Eine Landschaft auf zwei Bildschirmen",
            "2つの画面に広がる風景",
            "双屏，一幅风景"); } }
        public static string WideBody { get { return Pick(
            "Span adds new mountain ridges and more room for the tree. The moon stays round across both screens.",
            "No modo Estender, a árvore ganha espaço entre novas montanhas e a lua mantém seu formato.",
            "Al extender el paisaje, surgen nuevas montañas. El árbol gana espacio y la luna sigue redonda.",
            "Le paysage étendu gagne de nouvelles crêtes. L’arbre respire et la lune reste ronde.",
            "Im Panorama erscheinen neue Bergketten. Der Baum hat mehr Platz und der Mond bleibt rund.",
            "画面を拡張すると新たな山並みが現れ、木がゆったりと枝を広げます。月も丸いままです。",
            "扩展模式绘制出新的山脊，树冠有了更多舒展的空间，月亮也保持圆润。"); } }
        public static string EcoTitle { get { return Pick(
            "Smooth motion in Eco",
            "Fluidez no modo Econômico",
            "Movimiento fluido en modo Eco",
            "Des animations fluides en mode Éco",
            "Flüssige Bewegung im Eco-Modus",
            "エコモードでも滑らかに",
            "节能模式更流畅"); } }
        public static string EcoBody { get { return Pick(
            "Eco keeps your chosen frame rate even when the mouse is still. Pick 15, 24 or 30 FPS in Studio.",
            "O modo Econômico mantém a taxa escolhida mesmo com o mouse parado. Escolha 15, 24 ou 30 FPS no Studio.",
            "El modo Eco mantiene la tasa elegida aunque no muevas el ratón. Elige 15, 24 o 30 FPS en Studio.",
            "Le mode Éco conserve la cadence choisie même si la souris reste immobile. Choisissez 15, 24 ou 30 images/s.",
            "Auch bei ruhender Maus behält der Eco-Modus die gewählte Bildrate bei. Wähle 15, 24 oder 30 FPS.",
            "マウスを止めても設定したフレームレートが維持されます。Studio で 15、24、30 FPS から選べます。",
            "即使鼠标静止，节能模式也会保持所选帧率。可在 Studio 中选择 15、24 或 30 FPS。"); } }
        public static string SkyTitle { get { return Pick(
            "A gentler change of light",
            "Mudanças de luz mais suaves",
            "Cambios de luz más suaves",
            "Une lumière plus douce",
            "Sanftere Lichtwechsel",
            "より自然な光の変化",
            "光线变化更柔和"); } }
        public static string SkyBody { get { return Pick(
            "As the sun moves, Sakura refreshes the sky in small steps to reduce sudden spikes in CPU usage.",
            "À medida que o sol se move, o Sakura atualiza o céu em pequenas etapas para reduzir picos de CPU.",
            "Con el paso del sol, Sakura actualiza el cielo en pequeños pasos para reducir los picos de uso de CPU.",
            "Sakura actualise le ciel par étapes au fil du soleil pour limiter les pics d’utilisation du processeur.",
            "Mit dem Sonnenlauf aktualisiert Sakura den Himmel schrittweise und reduziert so CPU-Spitzen.",
            "太陽の動きに合わせて空を少しずつ描き直し、CPU 負荷の急上昇を抑えます。",
            "随着太阳移动，Sakura 分步更新天空，减少 CPU 占用率的突然攀升。"); } }
    }
}

namespace Sakura.Application
{
    public static partial class Ui
    {
        public const string NotesVersion = "0.12.0";
        public const string ReleaseName = "After the Storm";
        public static string WhatsNew { get { return Pick(
            "What’s new",
            "Novidades",
            "Novedades",
            "Nouveautés",
            "Neuigkeiten",
            "新機能",
            "更新内容"); } }
        public static string Contemplate { get { return Pick(
            "Full screen",
            "Tela cheia",
            "Pantalla completa",
            "Plein écran",
            "Vollbild",
            "全画面",
            "全屏"); } }
        public static string WeatherTitle { get { return Pick(
            "After the rain",
            "Depois da chuva",
            "Tras la lluvia",
            "Après la pluie",
            "Nach dem Regen",
            "雨上がり",
            "雨后初晴"); } }
        public static string WeatherBody { get { return Pick(
            "The lake remembers rain. Mist drifts over the water as sunlight filters through the branches. A low sun can bring a rainbow.",
            "A névoa cobre o lago e a luz atravessa os galhos. Com o sol baixo, pode surgir um arco-íris.",
            "El lago recuerda la lluvia. La niebla se desliza sobre el agua y la luz atraviesa las ramas. Con el sol bajo puede salir un arcoíris.",
            "La brume glisse sur le lac. La lumière traverse les branches. Un soleil bas peut révéler un arc-en-ciel.",
            "Nach Regen zieht Nebel über den See. Licht fällt durch die Äste. Bei tief stehender Sonne kann ein Regenbogen erscheinen.",
            "雨の名残が湖面を漂う霧に変わり、枝の間から光が差し込みます。太陽が低いときは虹が見えることもあります。",
            "雨后，湖面薄雾流动，阳光穿过枝叶。太阳低垂时，还有机会看到彩虹。"); } }
        public static string SkyTitle { get { return Pick(
            "A sky in motion",
            "Um céu em movimento",
            "Un cielo en movimiento",
            "Un ciel en mouvement",
            "Ein Himmel in Bewegung",
            "移ろう空",
            "流动的天空"); } }
        public static string SkyBody { get { return Pick(
            "Clouds drift with the wind. Birds flap and glide as the skies clear. Location and time set the positions of 320 stars.",
            "O vento move as nuvens. As aves voltam a bater as asas e planar. À noite, a posição de 320 estrelas reflete o local e a hora.",
            "El viento mueve las nubes. Las aves alternan aleteo y planeo. De noche, la posición de 320 estrellas depende del lugar y la hora.",
            "Le vent pousse les nuages. Les oiseaux battent des ailes puis planent. La position de 320 étoiles dépend du lieu et de l’heure.",
            "Wolken ziehen vorbei, Vögel gleiten im Wind. Ort und Zeit bestimmen die Position von 320 Sternen.",
            "風に雲が流れ、晴れ間に鳥たちが羽ばたき、滑空します。夜は場所と時刻に合わせて320個の恒星の位置を計算します。",
            "浮云随风飘动，鸟群在雨后振翅、滑翔。夜空中 320 颗恒星的位置随地点和时间变化。"); } }
        public static string ViewTitle { get { return Pick(
            "Contemplation mode",
            "Modo contemplação",
            "Modo contemplación",
            "Mode contemplation",
            "Vollbildansicht",
            "鑑賞モード",
            "沉浸模式"); } }
        public static string ViewBody { get { return Pick(
            "Choose Full screen to hide desktop icons across your displays. Press Esc or right-click to return.",
            "Use Tela cheia para ocultar os ícones nos seus monitores. Pressione Esc ou clique com o botão direito para voltar.",
            "Usa Pantalla completa para ocultar los iconos en tus monitores. Pulsa Esc o haz clic derecho para volver.",
            "Le mode Plein écran masque les icônes sur vos écrans. Appuyez sur Échap ou faites un clic droit pour revenir.",
            "Vollbild blendet die Desktopsymbole auf deinen Bildschirmen aus. Mit Esc oder Rechtsklick kehrst du zurück.",
            "全画面で各画面のデスクトップアイコンを隠せます。Esc キーまたは右クリックで戻ります。",
            "选择全屏可隐藏各显示器上的桌面图标。按 Esc 或点击鼠标右键即可返回。"); } }
        public static string PerformanceTitle { get { return Pick(
            "Lighter reflections",
            "Reflexos mais leves",
            "Reflejos más eficientes",
            "Des reflets plus légers",
            "Effizientere Spiegelungen",
            "水面描画の軽量化",
            "更高效的倒影渲染"); } }
        public static string PerformanceBody { get { return Pick(
            "Wind and ripples reuse calculations. Reflections keep the fine lines of each ASCII character.",
            "Vento e ondas reaproveitam cálculos. Os reflexos preservam os traços finos de cada caractere ASCII.",
            "El viento y las ondas reutilizan cálculos. Los reflejos conservan los trazos finos de cada carácter ASCII.",
            "Le vent et les vagues réutilisent des calculs. Les reflets gardent les traits fins des caractères ASCII.",
            "Wind und Wellen nutzen Berechnungen mehrfach. Feine ASCII-Linien bleiben im Spiegelbild erhalten.",
            "風や波の計算結果を再利用し、水面に映る ASCII 文字の細い線まで描きます。",
            "风和波纹复用计算结果，水中倒影保留了 ASCII 字符的细腻笔画。"); } }
    }
}

using System;
using System.Globalization;

namespace Sakura.Application
{
    // The UI and tray have separate processes. Each selects its own catalog
    // when loading preferences. The language tags are stable across releases.
    public static partial class Ui
    {
        public static readonly string[] Tags = { "en", "pt-BR", "es", "fr", "de", "ja", "zh-Hans" };
        public static readonly string[] Names = { "English", "Português (BR)", "Español", "Français", "Deutsch", "日本語", "简体中文" };
        public static readonly string Default = Normalize(CultureInfo.CurrentUICulture.Name);
        public static string LanguageTag = Default;
        public static string Normalize(string tag)
        {
            string code = (tag ?? "").Split('-')[0];
            foreach (string name in Tags)
                if (name.Split('-')[0].Equals(code, StringComparison.OrdinalIgnoreCase)) return name;
            return "en";
        }
        static string Pick(string en, string pt, string es, string fr, string de, string ja, string zh)
        {
            switch (LanguageTag)
            {
                case "pt-BR": return pt;
                case "es": return es;
                case "fr": return fr;
                case "de": return de;
                case "ja": return ja;
                case "zh-Hans": return zh;
                default: return en;
            }
        }

        public static string Language { get { return Pick(
            "Language",
            "Idioma",
            "Idioma",
            "Langue",
            "Sprache",
            "言語",
            "语言"); } }
        public static string Watch { get { return Pick(
            "Watch the opening",
            "Ver a transição",
            "Ver la transición",
            "Voir l’animation",
            "Intro ansehen",
            "演出を見る",
            "观看开场"); } }
        public static string On { get { return Pick(
            "on",
            "ativado",
            "activado",
            "activé",
            "aktiviert",
            "オン",
            "已开启"); } }
        public static string Off { get { return Pick(
            "off",
            "desativado",
            "desactivado",
            "désactivé",
            "deaktiviert",
            "オフ",
            "已关闭"); } }
        public static string Displays { get { return Pick(
            "Displays",
            "Monitores",
            "Pantallas",
            "Écrans",
            "Monitore",
            "ディスプレイ",
            "显示器设置"); } }
        public static string Single { get { return Pick(
            "Single display",
            "Um monitor",
            "Una pantalla",
            "Un seul écran",
            "Ein Monitor",
            "1 画面のみ",
            "仅一个屏幕"); } }
        public static string Duplicate { get { return Pick(
            "Duplicate",
            "Duplicar",
            "Duplicar",
            "Dupliquer",
            "Duplizieren",
            "複製",
            "复制"); } }
        public static string Span { get { return Pick(
            "Span",
            "Estender",
            "Extender",
            "Étendre",
            "Erweitern",
            "横に拡張",
            "横向扩展"); } }
        public static string SingleHelp { get { return Pick(
            "Select a display to show Sakura there.",
            "Escolha um monitor para exibir o Sakura.",
            "Elige una pantalla para mostrar Sakura.",
            "Choisissez l’écran où afficher Sakura.",
            "Wähle den Monitor für Sakura aus.",
            "Sakura を表示する画面を選びます。",
            "选择一个屏幕来显示 Sakura。"); } }
        public static string DuplicateHelp { get { return Pick(
            "The same scene moves in sync on every display.",
            "A mesma cena se move em sincronia em todos os monitores.",
            "La misma escena se mueve en sincronía en todas las pantallas.",
            "La même scène s’anime en même temps sur tous les écrans.",
            "Die gleiche Szene bewegt sich auf allen Monitoren synchron.",
            "すべての画面で同じシーンが同期して動きます。",
            "在所有屏幕上同步播放同一场景。"); } }
        public static string SpanHelp { get { return Pick(
            "One continuous scene stretches across your displays.",
            "Uma cena contínua se estende pelos monitores.",
            "Una escena continua se extiende por las pantallas.",
            "Un seul paysage s’étend sur tous vos écrans.",
            "Eine durchgehende Szene erstreckt sich über alle Monitore.",
            "一つの風景が画面をまたいで広がります。",
            "让一幅连续的画面横跨所有屏幕。"); } }
        public static string ConnectHelp { get { return Pick(
            "Connect another display to duplicate or span the scene.",
            "Conecte outro monitor para duplicar ou estender a cena.",
            "Conecta otra pantalla para duplicar o extender la escena.",
            "Connectez un autre écran pour dupliquer ou étendre la scène.",
            "Verbinde einen weiteren Monitor zum Duplizieren oder Erweitern.",
            "複製や拡張には別の画面を接続してください。",
            "请连接另一台显示器以复制或扩展场景。"); } }
        public static string HorizontalHelp { get { return Pick(
            "To span the scene, set all displays to landscape and arrange them side by side in Windows.",
            "Para estender, escolha a orientação paisagem e alinhe os monitores lado a lado no Windows.",
            "Para extender, coloca las pantallas en horizontal y una junto a otra en Windows.",
            "Pour étendre la scène, placez les écrans en mode paysage côte à côte dans Windows.",
            "Zum Erweitern alle Monitore in Windows im Querformat nebeneinander anordnen.",
            "拡張するには、Windows ですべての画面を横向きにして左右に並べてください。",
            "要扩展场景，请在 Windows 中将所有显示器设为横屏并左右排列。"); } }
        public static string Monitor { get { return Pick(
            "Display",
            "Monitor",
            "Pantalla",
            "Écran",
            "Monitor",
            "画面",
            "显示器"); } }
        public static string Main { get { return Pick(
            "Primary",
            "Principal",
            "Principal",
            "Principal",
            "Hauptbildschirm",
            "メイン",
            "主屏"); } }
        public static string Change { get { return Pick(
            "Switch display",
            "Trocar monitor",
            "Cambiar pantalla",
            "Changer d’écran",
            "Monitor wechseln",
            "画面を切り替え",
            "切换显示器"); } }
        public static string Detail { get { return Pick(
            "Detailed",
            "Detalhado",
            "Detallado",
            "Détaillé",
            "Detailliert",
            "高精細",
            "精细"); } }
        public static string Eco { get { return Pick(
            "Eco",
            "Econômico",
            "Ahorro",
            "Éco",
            "Energiesparend",
            "省電力",
            "节能"); } }
        public static string Tagline { get { return Pick(
            "A living world, written in code.",
            "Um mundo vivo, escrito em código.",
            "Un mundo vivo, escrito en código.",
            "Un monde vivant, écrit en code.",
            "Eine Welt aus Code erwacht zum Leben.",
            "コードから生まれた、生きている世界。",
            "用代码写就的世界，生生不息。"); } }
        public static string Brush { get { return Pick(
            "Brush the blossoms with your mouse.",
            "Mova o mouse entre as flores.",
            "Pasa el cursor entre las flores.",
            "Effleurez les fleurs avec la souris.",
            "Streiche mit der Maus über die Blüten.",
            "マウスで花をそっとなぞると、",
            "用鼠标轻拂花朵，"); } }
        public static string Lake { get { return Pick(
            "Watch the petals drift down to the lake.",
            "Veja as pétalas alcançarem o lago.",
            "Mira cómo los pétalos caen al lago.",
            "Les pétales se posent sur le lac.",
            "Sieh zu, wie die Blütenblätter zum See treiben.",
            "花びらが湖へと舞い落ちます。",
            "看花瓣飘落湖面。"); } }
        public static string Start { get { return Pick(
            "Get started",
            "Começar",
            "Empezar",
            "Commencer",
            "Los geht’s",
            "はじめる",
            "开始"); } }
        public static string Back { get { return Pick(
            "Back",
            "Voltar",
            "Volver",
            "Retour",
            "Zurück",
            "戻る",
            "返回"); } }
        public static string Scene { get { return Pick(
            "Your scene",
            "Seu cenário",
            "Tu paisaje",
            "Votre paysage",
            "Deine Szene",
            "シーン設定",
            "场景设置"); } }
        public static string Where { get { return Pick(
            "Where should Sakura bloom?",
            "Onde o Sakura vai florescer?",
            "¿Dónde florecerá Sakura?",
            "Où Sakura va-t-il fleurir ?",
            "Wo soll Sakura blühen?",
            "どの画面に桜を咲かせますか？",
            "让樱花在哪块屏幕上绽放？"); } }
        public static string Quality { get { return Pick(
            "Quality",
            "Qualidade",
            "Calidad",
            "Qualité",
            "Qualität",
            "画質",
            "画质"); } }
        public static string Slow { get { return Pick(
            "720p · Saves power when idle",
            "720p com economia em repouso",
            "720p · Ahorro en reposo",
            "720p · Économie au repos",
            "720p · Spart Energie im Leerlauf",
            "720p · 待機時に消費電力を抑える",
            "720p · 空闲时节能"); } }
        public static string Smooth { get { return Pick(
            "1440p · Continuous motion",
            "1440p com movimento contínuo",
            "1440p · Movimiento continuo",
            "1440p · Animation fluide",
            "1440p · Gleichmäßige Bewegung",
            "1440p · なめらかな動き",
            "1440p · 持续流畅的动画"); } }
        public static string Night { get { return Pick(
            "Keep the night sky",
            "Manter o céu noturno",
            "Mantener el cielo nocturno",
            "Garder le ciel nocturne",
            "Nachthimmel beibehalten",
            "常に夜空を表示",
            "始终显示夜空"); } }
        public static string Continue { get { return Pick(
            "Continue",
            "Continuar",
            "Continuar",
            "Continuer",
            "Weiter",
            "次へ",
            "继续"); } }
        public static string Ready { get { return Pick(
            "All set",
            "Tudo pronto",
            "Todo listo",
            "Tout est prêt",
            "Alles bereit",
            "準備完了",
            "准备就绪"); } }
        public static string Almost { get { return Pick(
            "Almost there",
            "Quase lá",
            "Ya casi está",
            "Encore un instant",
            "Fast geschafft",
            "あと少し",
            "即将完成"); } }
        public static string Account { get { return Pick(
            "Only for your Windows account.",
            "Instalação só para sua conta do Windows.",
            "Solo para tu cuenta de Windows.",
            "Pour votre compte Windows uniquement.",
            "Nur für dein Windows-Konto.",
            "現在のユーザーのみにインストールします。",
            "仅为当前 Windows 用户安装。"); } }
        public static string NoInstall { get { return Pick(
            "The preview runs without installation.",
            "A prévia não instala arquivos no Windows.",
            "La vista previa no requiere instalación.",
            "Aperçu sans installation.",
            "Vorschau ohne Installation.",
            "インストールせずにプレビューできます。",
            "无需安装即可预览。"); } }
        public static string NightSky { get { return Pick(
            "Night sky",
            "Céu noturno",
            "Cielo nocturno",
            "Ciel nocturne",
            "Nachthimmel",
            "夜空",
            "夜空"); } }
        public static string Cycle { get { return Pick(
            "Sun and Moon cycle in São Paulo",
            "Ciclo solar e lunar de São Paulo",
            "Ciclo solar y lunar de São Paulo",
            "Cycle solaire et lunaire de São Paulo",
            "Sonne und Mond in São Paulo",
            "サンパウロの太陽と月の周期",
            "圣保罗的日月周期"); } }
        public static string Startup { get { return Pick(
            "Start with Windows",
            "Iniciar com o Windows",
            "Iniciar con Windows",
            "Lancer au démarrage de Windows",
            "Mit Windows starten",
            "Windows 起動時に実行",
            "随 Windows 启动"); } }
        public static string Skip { get { return Pick(
            "Skip the opening animation",
            "Pular animação de abertura",
            "Omitir la animación inicial",
            "Ignorer l’animation d’ouverture",
            "Startanimation überspringen",
            "開始アニメーションをスキップ",
            "跳过开场动画"); } }
        public static string Preparing { get { return Pick(
            "Preparing…",
            "Preparando…",
            "Preparando…",
            "Préparation…",
            "Vorbereitung…",
            "準備中…",
            "正在准备…"); } }
        public static string InstallApp { get { return Pick(
            "Install Sakura",
            "Instalar Sakura",
            "Instalar Sakura",
            "Installer Sakura",
            "Sakura installieren",
            "Sakura をインストール",
            "安装 Sakura"); } }
        public static string Preview { get { return Pick(
            "Open preview",
            "Abrir prévia",
            "Vista previa",
            "Voir l’aperçu",
            "Vorschau öffnen",
            "プレビューを開く",
            "打开预览"); } }
        public static string Local { get { return Pick(
            "Local preview",
            "Prévia local",
            "Vista previa local",
            "Aperçu local",
            "Lokale Vorschau",
            "プレビュー中",
            "本地预览"); } }
        public static string Active { get { return Pick(
            "Active on desktop",
            "Ativo no desktop",
            "Activo en el escritorio",
            "Actif sur le bureau",
            "Auf dem Desktop aktiv",
            "デスクトップで実行中",
            "已在桌面启用"); } }
        public static string Paused { get { return Pick(
            "Paused",
            "Em pausa",
            "En pausa",
            "En pause",
            "Pausiert",
            "一時停止中",
            "已暂停"); } }
        public static string Fps { get { return Pick(
            "Frames per second",
            "Quadros por segundo",
            "Fotogramas por segundo",
            "Images par seconde",
            "Bilder pro Sekunde",
            "フレームレート",
            "每秒帧数"); } }
        public static string Touch { get { return Pick(
            "Mouse interaction",
            "Interação com o mouse",
            "Interacción con el ratón",
            "Interaction avec la souris",
            "Mausinteraktion",
            "マウスに反応",
            "鼠标互动"); } }
        public static string Petals { get { return Pick(
            "Petals in the wind",
            "Pétalas ao vento",
            "Pétalos al viento",
            "Pétales dans le vent",
            "Blütenblätter im Wind",
            "風に舞う花びら",
            "随风飘舞的花瓣"); } }
        public static string Flies { get { return Pick(
            "Fireflies",
            "Vaga-lumes",
            "Luciérnagas",
            "Lucioles",
            "Glühwürmchen",
            "蛍",
            "萤火虫"); } }
        public static string Stars { get { return Pick(
            "Twinkling stars and meteors",
            "Brilho das estrelas e meteoros",
            "Estrellas y meteoros",
            "Scintillement des étoiles et météores",
            "Funkelnde Sterne und Sternschnuppen",
            "星のまたたきと流れ星",
            "闪烁的星光与流星"); } }
        public static string Home { get { return Pick(
            "Back to start",
            "Voltar ao início",
            "Volver al inicio",
            "Retour à l’accueil",
            "Zum Start",
            "最初に戻る",
            "返回首页"); } }
        public static string City { get { return Pick(
            "City","Cidade","Ciudad","Ville",
            "Stadt","都市","城市"); } }
        public static string FindCity { get { return Pick(
            "Choose city","Escolher cidade","Elegir ciudad","Choisir la ville",
            "Stadt wählen","都市を選択","选择城市"); } }
        public static string CityHint { get { return Pick(
            "Search by city or city, region","Busque por cidade ou cidade, estado","Busca ciudad o ciudad, región","Ville ou ville, région",
            "Stadt oder Stadt, Region","都市名または都市名, 地域","城市名或城市名, 地区"); } }
        public static string CityTip { get { return Pick(
            "Try “Santos, SP” or “Lisbon”.","Experimente “Santos, SP” ou “Lisboa”.","Prueba “Santos, SP” o “Madrid”.","Essayez « Paris » ou « Santos, SP ».",
            "Zum Beispiel „Santos, SP“ oder „Berlin“.","例 Tokyo または Santos, SP","例如 Beijing 或 Santos, SP"); } }
        public static string NoCity { get { return Pick(
            "No match. Try another spelling.","Nenhum resultado. Tente outra grafia.","Sin resultados. Prueba otro nombre.","Aucun résultat. Essayez une autre orthographe.",
            "Keine Treffer. Andere Schreibweise versuchen.","該当なし。別の表記をお試しください。","未找到结果，请尝试其他拼写。"); } }
        public static string CityDefault { get { return Pick(
            "Default","Padrão","Predeterminada","Par défaut",
            "Standard","既定","默认"); } }
        public static string CityManual { get { return Pick(
            "Manual","Manual","Manual","Manuel",
            "Manuell","手動","手动"); } }
        public static string Estimated { get { return Pick(
            "Windows · Estimated","Windows · Estimada","Windows · Estimada","Windows · Estimation",
            "Windows · Geschätzt","Windows · 推定","Windows · 估算"); } }
        public static string NearbyUnknown { get { return Pick(
            "City not identified","Cidade não identificada","Ciudad sin identificar","Ville non identifiée",
            "Stadt unbekannt","都市を特定できません","城市未知"); } }
        public static string CityLocal { get { return Pick(
            "Offline search","Busca offline","Búsqueda sin conexión","Recherche hors ligne",
            "Offline-Suche","オフライン検索","离线搜索"); } }
        public static string ResetCity { get { return Pick(
            "Reset to São Paulo","Restaurar São Paulo","Restablecer São Paulo","Rétablir São Paulo",
            "São Paulo wiederherstellen","サンパウロに戻す","恢复为圣保罗"); } }
        public static string NextResults { get { return Pick(
            "Next results","Próximos resultados","Siguientes resultados","Résultats suivants",
            "Weiter","次の結果","下一页"); } }
        public static string PreviousResults { get { return Pick(
            "Previous results","Resultados anteriores","Resultados anteriores","Résultats précédents",
            "Zurück","前の結果","上一页"); } }
        public static string Weather { get { return Pick(
            "Weather","Clima","Clima","Météo",
            "Wetter","天気","天气"); } }
        public static string Device { get { return Pick(
            "Device location","Localização do PC","Ubicación del PC","Position du PC",
            "Gerätestandort","現在地","设备位置"); } }
        public static string Locate { get { return Pick(
            "Use Windows location","Usar localização do Windows","Usar ubicación de Windows","Utiliser la position Windows",
            "Windows-Standort nutzen","Windows の位置情報を使う","使用 Windows 定位"); } }
        public static string LocationUnavailable { get { return Pick(
            "Location unavailable. Check Windows location settings.","Localização indisponível. Confira a localização no Windows.","Ubicación no disponible. Revisa los ajustes de Windows.","Position indisponible. Vérifiez vos paramètres Windows.",
            "Standort fehlt. Windows-Einstellungen prüfen.","Windows の位置情報の設定をご確認ください。","位置不可用。请检查 Windows 定位设置。"); } }
        public static string Privacy { get { return Pick(
            "Saves the city and approximate region (0.1°) on this PC.","Salva a cidade e a região aproximada (0,1°) neste PC.","Guarda la zona (0,1°) para el sol y las estaciones.","Zone arrondie (0,1°) pour le soleil et les saisons.",
            "Region (0,1°) für Sonne und Jahreszeiten speichern.","太陽と季節のために、およその位置（0.1°）を保存します。","保存大致区域（0.1°），用于太阳和季节。"); } }
        public static string PrivacyLive { get { return Pick(
            "Only Live sends this area to Open-Meteo every 15 min.","Só o modo Ao vivo envia a região ao Open-Meteo a cada 15 min.","Solo En vivo envía la zona a Open-Meteo cada 15 min.","Seul le direct envoie la zone à Open-Meteo toutes les 15 min.",
            "Nur Live sendet die Region alle 15 Min. an Open-Meteo.","ライブ時のみ、15 分ごとに地域を Open-Meteo に送信します。","仅实时模式每 15 分钟向 Open-Meteo 发送区域。"); } }
        public static string Unavailable { get { return Pick(
            "No recent data · Offline","Sem dados recentes · Offline","Sin datos recientes · Sin conexión","Données indisponibles · Hors ligne",
            "Keine aktuellen Daten · Offline","最新データなし · オフライン","暂无最新数据 · 离线"); } }
        public static string LocalCalendar { get { return Pick(
            "Follows your hemisphere","Segue o seu hemisfério","Según tu hemisferio","Selon votre hémisphère",
            "Für deine Hemisphäre","現在の半球に合わせる","跟随所在半球"); } }
        public static string ClearSky { get { return Pick(
            "Clear","Céu limpo","Despejado","Ciel dégagé",
            "Klar","晴れ","晴天"); } }
        public static string LiveSky { get { return Pick(
            "Live","Ao vivo","En vivo","En direct",
            "Live","ライブ","实时"); } }
        public static string Drizzle { get { return Pick(
            "Drizzle","Garoa","Llovizna","Bruine",
            "Nieselregen","霧雨","毛毛雨"); } }
        public static string Rain { get { return Pick(
            "Rain","Chuva","Lluvia","Pluie",
            "Regen","雨","下雨"); } }
        public static string Storm { get { return Pick(
            "Thunderstorm","Tempestade","Tormenta","Orage",
            "Gewitter","雷雨","雷暴"); } }
        public static string WeatherName(int index)
        {
            switch (index)
            {
                case 1: return LiveSky;
                case 2: return Drizzle;
                case 3: return Rain;
                case 4: return Storm;
                default: return ClearSky;
            }
        }
        public static string Seasons { get { return Pick(
            "Seasons","Estações","Estaciones","Saisons","Jahreszeiten","季節","季节"); } }
        public static string Calendar { get { return Pick(
            "Follows the São Paulo calendar", "Segue o calendário de São Paulo", "Según el calendario de São Paulo",
            "Selon le calendrier de São Paulo", "Nach dem Kalender von São Paulo", "サンパウロの暦に合わせる", "跟随圣保罗的季节"); } }
        public static string SeasonName(int index)
        {
            switch (index)
            {
                case 1: return Pick("Spring","Primavera","Primavera","Printemps","Frühling","春","春季");
                case 2: return Pick("Summer","Verão","Verano","Été","Sommer","夏","夏季");
                case 3: return Pick("Autumn","Outono","Otoño","Automne","Herbst","秋","秋季");
                case 4: return Pick("Winter","Inverno","Invierno","Hiver","Winter","冬","冬季");
                default: return Pick("Automatic","Automático","Automático","Automatique","Automatisch","自動","自动");
            }
        }
        public static string Cancel { get { return Pick(
            "Cancel","Cancelar","Cancelar","Annuler","Abbrechen","キャンセル","取消"); } }
        public static string RemoveAction { get { return Pick(
            "Uninstall","Desinstalar","Desinstalar","Désinstaller","Deinstallieren","アンインストール","卸载"); } }
        public static string UpdateAction { get { return Pick(
            "Update","Atualizar","Actualizar","Mettre à jour","Aktualisieren","更新","更新"); } }
        public static string ContinueAnimation { get { return Pick(
            "Resume", "Retomar", "Reanudar", "Reprendre", "Fortsetzen", "再開", "继续"); } }
        public static string AutoSave { get { return Pick(
            "Changes apply instantly", "Alterações em tempo real", "Cambios en tiempo real",
            "Modifications en direct", "Änderungen gelten sofort", "変更はすぐに反映されます", "更改即时生效"); } }
        public static string SaveFailed { get { return Pick(
            "Couldn’t save changes", "Falha ao salvar alterações", "No se guardaron los cambios",
            "Échec de l’enregistrement", "Speichern fehlgeschlagen", "変更を保存できませんでした", "无法保存更改"); } }
        public static string ErrorTitle { get { return Pick(
            "Something went wrong", "Algo deu errado", "Algo salió mal",
            "Une erreur est survenue", "Ein Fehler ist aufgetreten", "エラーが発生しました", "发生错误"); } }
        public static string Saved { get { return Pick(
            "Changes saved",
            "Alterações salvas",
            "Cambios guardados",
            "Modifications enregistrées",
            "Änderungen gespeichert",
            "変更を保存しました",
            "已保存更改"); } }
        public static string Install { get { return Pick(
            "Install",
            "Instalar",
            "Instalar",
            "Installer",
            "Installieren",
            "インストール",
            "安装"); } }
        public static string Pause { get { return Pick(
            "Pause",
            "Pausar",
            "Pausar",
            "Mettre en pause",
            "Pausieren",
            "一時停止",
            "暂停"); } }
        public static string Apply { get { return Pick(
            "Apply to desktop",
            "Usar no desktop",
            "Usar en escritorio",
            "Appliquer au bureau",
            "Übernehmen",
            "壁紙に設定",
            "应用到桌面"); } }
        public static string Close { get { return Pick(
            "Close",
            "Fechar",
            "Cerrar",
            "Fermer",
            "Schließen",
            "閉じる",
            "关闭"); } }
        public static string Petal { get { return Pick(
            "Everything starts with a single petal.",
            "Tudo começa com uma pétala.",
            "Todo empieza con un pétalo.",
            "Tout commence par un pétale.",
            "Alles beginnt mit einem Blütenblatt.",
            "すべては一枚の花びらから。",
            "一切始于一片花瓣。"); } }
        public static string Delayed { get { return Pick(
            "Still loading the scene.",
            "A cena demorou a abrir.",
            "La escena tarda en abrirse.",
            "Chargement en cours.",
            "Szene wird noch geladen.",
            "読み込み中です。",
            "场景仍在加载中。"); } }
        public static string OpenStudio { get { return Pick(
            "Open Sakura Studio",
            "Abrir Sakura Studio",
            "Abrir Sakura Studio",
            "Ouvrir Sakura Studio",
            "Sakura Studio öffnen",
            "Sakura Studio を開く",
            "打开 Sakura Studio"); } }
        public static string Resume { get { return Pick(
            "Resume animation",
            "Retomar animação",
            "Reanudar animación",
            "Reprendre l’animation",
            "Animation fortsetzen",
            "アニメーションを再開",
            "继续播放动画"); } }
        public static string Freeze { get { return Pick(
            "Freeze animation",
            "Congelar animação",
            "Congelar animación",
            "Figer l’animation",
            "Animation anhalten",
            "アニメーションを停止",
            "暂停动画"); } }
        public static string Exit { get { return Pick(
            "Quit Sakura",
            "Sair do Sakura",
            "Salir de Sakura",
            "Quitter Sakura",
            "Sakura beenden",
            "Sakura を終了",
            "退出 Sakura"); } }
        public static string Tour { get { return Pick(
            "T  tour    ·    1–4  scenes    ·    ← →  10 min    ·    ↑ ↓  day    ·    Home  now    ·    Esc  close",
            "T  ciclo    ·    1–4  cenas    ·    ← →  10 min    ·    ↑ ↓  dia    ·    Home  agora    ·    Esc  fechar",
            "T  ciclo    ·    1–4  escenas    ·    ← →  10 min    ·    ↑ ↓  día    ·    Home  ahora    ·    Esc  cerrar",
            "T  cycle    ·    1–4  scènes    ·    ← →  10 min    ·    ↑ ↓  jour    ·    Home  maintenant    ·    Esc  fermer",
            "T  Tour    ·    1–4  Szenen    ·    ← →  10 min    ·    ↑ ↓  Tag    ·    Home  jetzt    ·    Esc  schließen",
            "T  一日    ·    1–4  シーン    ·    ← →  10分    ·    ↑ ↓  日    ·    Home  現在    ·    Esc  閉じる",
            "T  巡览    ·    1–4  场景    ·    ← →  10 分钟    ·    ↑ ↓  天    ·    Home  现在    ·    Esc  关闭"); } }
        public static string Check { get { return Pick(
            "Check for updates",
            "Verificar atualizações",
            "Buscar actualizaciones",
            "Vérifier les mises à jour",
            "Updates suchen",
            "更新を確認",
            "检查更新"); } }
        public static string Checking { get { return Pick(
            "Checking…",
            "Verificando…",
            "Buscando…",
            "Vérification…",
            "Suche läuft…",
            "確認中…",
            "检查中…"); } }
        public static string Latest { get { return Pick(
            "Up to date",
            "Atualizado",
            "Al día",
            "À jour",
            "Aktuell",
            "最新版です",
            "已是最新"); } }
        public static string Update { get { return Pick(
            "Update to",
            "Atualizar para",
            "Actualizar a",
            "Installer",
            "Update auf",
            "更新する",
            "更新至"); } }
        public static string Download { get { return Pick(
            "Downloading…",
            "Baixando…",
            "Descargando…",
            "Téléchargement…",
            "Download läuft…",
            "ダウンロード中…",
            "下载中…"); } }
        public static string Retry { get { return Pick(
            "Check again",
            "Tentar de novo",
            "Reintentar",
            "Réessayer",
            "Erneut prüfen",
            "再確認",
            "重试"); } }
        public static string Confirm { get { return Pick(
            "Download the installer from GitHub and open it? Studio will close. Your settings will be kept.",
            "Baixar e abrir o instalador do GitHub? O Studio vai fechar. Suas preferências serão mantidas.",
            "¿Descargar y abrir el instalador de GitHub? Studio se cerrará. Se conservarán tus ajustes.",
            "Télécharger et ouvrir le programme d’installation depuis GitHub ? Studio va se fermer. Vos réglages seront conservés.",
            "Installationsdatei von GitHub herunterladen und öffnen? Studio wird geschlossen. Deine Einstellungen bleiben erhalten.",
            "GitHub からインストーラーをダウンロードして開きますか？ Studio は終了します。設定は保持されます。",
            "从 GitHub 下载安装程序并打开？Studio 将关闭，设置会保留。"); } }
        public static string Network { get { return Pick(
            "Could not verify the update. Try again later.",
            "Não foi possível verificar a atualização. Tente mais tarde.",
            "No se pudo verificar la actualización. Inténtalo más tarde.",
            "Échec de la vérification. Réessayez plus tard.",
            "Update konnte nicht geprüft werden. Versuche es später erneut.",
            "更新を確認できませんでした。後でもう一度お試しください。",
            "无法验证更新，请稍后重试。"); } }
        public static string Upgrade { get { return Pick(
            "Update Sakura and keep your settings? The wallpaper will restart.",
            "Atualizar o Sakura mantendo suas preferências? O wallpaper será reiniciado.",
            "¿Actualizar Sakura y conservar tus ajustes? El fondo se reiniciará.",
            "Mettre à jour Sakura en conservant vos réglages ? Le fond d’écran va redémarrer.",
            "Sakura aktualisieren und Einstellungen behalten? Der Hintergrund wird neu gestartet.",
            "設定を保持して Sakura を更新しますか？ 壁紙が再起動します。",
            "更新 Sakura 并保留设置？壁纸将重新启动。"); } }
        public static string Remove { get { return Pick(
            "Remove Sakura and its settings from this account?",
            "Remover o Sakura e suas preferências desta conta?",
            "¿Eliminar Sakura y sus ajustes de esta cuenta?",
            "Supprimer Sakura et ses réglages de ce compte ?",
            "Sakura und die Einstellungen dieses Kontos entfernen?",
            "このアカウントから Sakura と設定を削除しますか？",
            "从此账户中移除 Sakura 及其设置？"); } }
        public static string CloseStudio { get { return Pick(
            "Close Sakura Studio first.",
            "Feche o Sakura Studio primeiro.",
            "Cierra Sakura Studio primero.",
            "Fermez d’abord Sakura Studio.",
            "Schließe zuerst Sakura Studio.",
            "先に Sakura Studio を閉じてください。",
            "请先关闭 Sakura Studio。"); } }
        public static string Invalid { get { return Pick(
            "Unrecognized installation.",
            "Instalação não reconhecida.",
            "Instalación no reconocida.",
            "Installation non reconnue.",
            "Unbekannte Installation.",
            "インストールを認識できません。",
            "无法识别此安装。"); } }
        public static string Shortcut { get { return Pick(
            "Another application already uses this shortcut.",
            "Já existe um atalho de outro aplicativo com esse nome.",
            "Otra aplicación ya usa este acceso directo.",
            "Ce raccourci est déjà utilisé.",
            "Diese Verknüpfung ist bereits belegt.",
            "このショートカットは使用中です。",
            "此快捷方式已被占用。"); } }
        public static string Folder { get { return Pick(
            "The Sakura folder already exists. Check it before installing.",
            "Já existe uma pasta Sakura neste local. Abra o painel existente ou remova a instalação anterior.",
            "La carpeta Sakura ya existe. Revísala antes de instalar.",
            "Le dossier Sakura existe déjà. Vérifiez son contenu.",
            "Der Ordner Sakura existiert bereits. Bitte prüfe seinen Inhalt.",
            "Sakura フォルダーは既に存在します。内容を確認してください。",
            "Sakura 文件夹已存在，请先检查。"); } }
        public static string Stopping { get { return Pick(
            "The previous wallpaper is still closing.",
            "O wallpaper anterior ainda está encerrando.",
            "El fondo anterior aún se está cerrando.",
            "Le fond précédent se ferme encore.",
            "Der vorherige Hintergrund wird noch beendet.",
            "以前の壁紙を終了しています。",
            "之前的壁纸仍在关闭中。"); } }
        public static string DisplayError { get { return Pick(
            "Display unavailable.",
            "Monitor indisponível.",
            "Pantalla no disponible.",
            "Écran indisponible.",
            "Monitor nicht verfügbar.",
            "画面を利用できません。",
            "显示器不可用。"); } }
        public static string LayerError { get { return Pick(
            "Windows desktop layer unavailable. Try the preview.",
            "O Windows não disponibilizou a camada atrás dos ícones. Use a prévia.",
            "Escritorio no disponible. Prueba la vista previa.",
            "Bureau indisponible. Essayez l’aperçu.",
            "Desktop nicht verfügbar. Öffne die Vorschau.",
            "デスクトップが利用できません。プレビューをお試しください。",
            "桌面图层不可用，请尝试预览。"); } }
        public static string WindowError { get { return Pick(
            "Could not open the window.",
            "Não foi possível abrir a janela.",
            "No se pudo abrir la ventana.",
            "Impossible d’ouvrir la fenêtre.",
            "Fenster konnte nicht geöffnet werden.",
            "ウィンドウを開けません。",
            "无法打开窗口。"); } }
        public static string TrayError { get { return Pick(
            "System tray unavailable.",
            "Bandeja indisponível.",
            "Bandeja no disponible.",
            "Zone de notification indisponible.",
            "Infobereich nicht verfügbar.",
            "通知領域を利用できません。",
            "系统托盘不可用。"); } }
        public static string MoveError { get { return Pick(
            "Could not move the scene.",
            "Não foi possível mover a cena.",
            "No se pudo mover la escena.",
            "Impossible de déplacer la scène.",
            "Szene konnte nicht verschoben werden.",
            "シーンを移動できません。",
            "无法移动场景。"); } }
        public static string Package { get { return Pick(
            "Invalid package.",
            "Pacote inválido.",
            "Paquete no válido.",
            "Paquet non valide.",
            "Ungültiges Paket.",
            "無効なパッケージです。",
            "安装包无效。"); } }
    }
}

using System.Collections.Generic;

namespace StickBrawl
{
    // Menu labels in six languages. English is the first entry and the default at first start.
    static class Loc
    {
        public static readonly string[] Codes = { "en", "it", "es", "zh", "ja", "ko" };
        public static readonly string[] Names = { "English", "Italiano", "Español", "中文", "日本語", "한국어" };

        public static string Lang = "en";

        static readonly string[][] Rows = new string[][]
        {
            new string[] { "fighters", "Fighters", "Lottatori", "Luchadores", "格斗家", "闘士", "파이터" },
            new string[] { "mode", "Mode", "Modalità", "Modo", "模式", "モード", "모드" },
            new string[] { "rules", "Rules", "Regole", "Reglas", "规则", "ルール", "규칙" },
            new string[] { "speed", "Speed", "Velocità", "Velocidad", "速度", "速度", "속도" },
            new string[] { "size", "Size", "Dimensione", "Tamaño", "尺寸", "サイズ", "크기" },
            new string[] { "bg", "Background", "Sfondo", "Fondo", "背景", "背景", "배경" },
            new string[] { "weather", "Weather", "Meteo", "Clima", "天气", "天気", "날씨" },
            new string[] { "hand", "Hand of God", "La mano di Dio", "La mano de Dios", "上帝之手", "神の手", "신의 손" },
            new string[] { "extras", "Extras", "Extra", "Extras", "更多", "その他", "기타" },
            new string[] { "window", "Window", "Finestra", "Ventana", "窗口", "ウィンドウ", "창" },
            new string[] { "lang", "Language", "Lingua", "Idioma", "语言", "言語", "언어" },
            new string[] { "pause", "Pause", "Pausa", "Pausa", "暂停", "一時停止", "일시정지" },

            new string[] { "m.ffa", "Free-for-all", "Tutti contro tutti", "Todos contra todos", "混战", "乱闘", "난투" },
            new string[] { "m.teams2", "Teams 2", "Squadre 2", "Equipos 2", "队伍 2", "チーム2", "팀 2" },
            new string[] { "m.teams3", "Teams 3", "Squadre 3", "Equipos 3", "队伍 3", "チーム3", "팀 3" },
            new string[] { "m.teams4", "Teams 4", "Squadre 4", "Equipos 4", "队伍 4", "チーム4", "팀 4" },

            new string[] { "r.normal", "Normal", "Normale", "Normal", "普通", "通常", "일반" },
            new string[] { "r.king", "King", "Re", "Rey", "王者", "王", "왕" },
            new string[] { "r.boss", "Boss", "Boss", "Jefe", "首领", "ボス", "보스" },
            new string[] { "r.ladder", "Ladder", "Scala", "Escalera", "天梯", "はしご", "사다리" },
            new string[] { "r.survival", "Survival", "Sopravvivenza", "Supervivencia", "生存", "サバイバル", "서바이벌" },
            new string[] { "r.tournament", "Tournament", "Torneo", "Torneo", "锦标赛", "トーナメント", "토너먼트" },
            new string[] { "r.random", "Random", "Casuale", "Aleatoria", "随机", "ランダム", "무작위" },

            new string[] { "b.plain", "Plain", "Semplice", "Liso", "纯色", "無地", "단색" },
            new string[] { "b.dojo", "Dojo", "Dojo", "Dojo", "道场", "道場", "도장" },
            new string[] { "b.rooftop", "Rooftop", "Tetto", "Azotea", "屋顶", "屋上", "옥상" },
            new string[] { "b.comic", "Comic", "Fumetto", "Cómic", "漫画", "コミック", "코믹" },
            new string[] { "b.daynight", "Day / Night", "Giorno / Notte", "Día / Noche", "昼夜", "昼/夜", "낮/밤" },
            new string[] { "b.arena", "Arena", "Arena", "Arena", "竞技场", "アリーナ", "아레나" },
            new string[] { "b.picture", "Picture", "Immagine", "Imagen", "图片", "画像", "그림" },
            new string[] { "b.random", "Random every 3 rounds", "Casuale ogni 3 round", "Aleatorio cada 3 rondas", "每 3 回合随机", "3ラウンドごとにランダム", "3라운드마다 무작위" },
            new string[] { "pic.choose", "Choose a picture...", "Scegli un'immagine...", "Elegir una imagen...", "选择图片...", "画像を選ぶ...", "그림 선택..." },
            new string[] { "pic.bright", "Picture brightness", "Luminosità immagine", "Brillo de la imagen", "图片亮度", "画像の明るさ", "그림 밝기" },

            new string[] { "w.off", "Off", "No", "No", "无", "なし", "없음" },
            new string[] { "w.rain", "Rain", "Pioggia", "Lluvia", "雨", "雨", "비" },
            new string[] { "w.snow", "Snow", "Neve", "Nieve", "雪", "雪", "눈" },
            new string[] { "w.random", "Random", "Casuale", "Aleatorio", "随机", "ランダム", "무작위" },

            new string[] { "h.shock", "Divine shockwave", "Onda d'urto divina", "Onda expansiva divina", "神圣冲击波", "神の衝撃波", "신의 충격파" },
            new string[] { "h.bolt", "Divine lightning", "Fulmine divino", "Rayo divino", "神圣闪电", "神の雷", "신의 번개" },
            new string[] { "h.freeze", "Divine freeze", "Congelamento divino", "Congelación divina", "神圣冰冻", "神の凍結", "신의 빙결" },
            new string[] { "h.drag", "Divine drag", "Trascinamento divino", "Arrastre divino", "神圣拖拽", "神の引きずり", "신의 끌기" },
            new string[] { "h.life", "Divine life", "Vita divina", "Vida divina", "神圣生命", "神の命", "신의 생명" },
            new string[] { "h.off", "None", "Nessuno", "Ninguno", "无", "なし", "없음" },

            new string[] { "x.platforms", "Platforms", "Piattaforme", "Plataformas", "平台", "足場", "발판" },
            new string[] { "x.moving", "Moving platforms", "Piattaforme mobili", "Plataformas móviles", "移动平台", "動く足場", "움직이는 발판" },
            new string[] { "x.props", "Crates and barrels", "Casse e barili", "Cajas y barriles", "木箱和木桶", "木箱と樽", "상자와 통" },
            new string[] { "x.items", "Items (staff, boomerang, heart, bomb, hammer)", "Oggetti (bastone, boomerang, cuore, bomba, martello)", "Objetos (bastón, bumerán, corazón, bomba, martillo)", "道具（长棍、回旋镖、爱心、炸弹、铁锤）", "アイテム（棒、ブーメラン、ハート、爆弾、ハンマー）", "아이템(봉, 부메랑, 하트, 폭탄, 망치)" },
            new string[] { "x.signature", "Signature styles", "Stili in firma", "Estilos propios", "专属流派", "専属流派", "전용 유파" },
            new string[] { "x.headgear", "Head gear (headbands, masks, caps, topknots)", "Copricapi (fasce, maschere, cappelli, chignon)", "Tocados (cintas, máscaras, gorras, moños)", "头饰（头带、面具、帽子、发髻）", "頭飾り（鉢巻き、面、帽子、髷）", "머리 장식(머리띠, 가면, 모자, 상투)" },
            new string[] { "x.super", "Special moves", "Colpi speciali", "Golpes especiales", "必杀技", "必殺技", "필살기" },
            new string[] { "x.magic", "Magic", "Magia", "Magia", "魔法", "魔法", "마법" },
            new string[] { "x.ninja", "Ninjutsu", "Ninjutsu", "Ninjutsu", "忍术", "忍術", "닌술" },
            new string[] { "x.hp", "Health bars", "Barre della vita", "Barras de vida", "生命条", "体力バー", "체력 바" },
            new string[] { "x.colorful", "Colour per fighter", "Colore per lottatore", "Color por luchador", "每名格斗家颜色", "闘士ごとの色", "파이터별 색" },
            new string[] { "x.score", "Score", "Punteggio", "Puntuación", "计分", "スコア", "점수" },
            new string[] { "x.sound", "Sound", "Suoni", "Sonido", "音效", "効果音", "효과음" },
            new string[] { "x.slowmo", "Slow-motion finish", "Finale al rallentatore", "Final a cámara lenta", "慢动作终结", "スローモーションの決着", "슬로모션 마무리" },
            new string[] { "x.replay", "Knockout replay", "Replay del KO", "Repetición del KO", "KO 回放", "KOリプレイ", "KO 리플레이" },
            new string[] { "x.reducemotion", "Reduce flashing and shake", "Riduci lampeggi e scosse", "Reducir destellos y temblor", "减少闪烁与震动", "点滅と揺れを抑える", "깜빡임과 흔들림 줄이기" },

            new string[] { "n.reset", "Reset size", "Ripristina dimensione", "Restablecer tamaño", "重置大小", "サイズを戻す", "크기 초기화" },
            new string[] { "n.top", "Always on top", "Sempre in primo piano", "Siempre encima", "总在最前", "常に手前に表示", "항상 위에" },
            new string[] { "n.quit", "Quit", "Esci", "Salir", "退出", "終了", "종료" },
            new string[] { "tray.show", "Show", "Mostra", "Mostrar", "显示", "表示", "보이기" }
        };

        static Dictionary<string, string[]> map;

        static void Ensure()
        {
            if (map != null) return;
            map = new Dictionary<string, string[]>();
            for (int i = 0; i < Rows.Length; i++) map[Rows[i][0]] = Rows[i];
        }

        public static int Index
        {
            get
            {
                for (int i = 0; i < Codes.Length; i++) if (Codes[i] == Lang) return i;
                return 0;
            }
        }

        // The label for a key in the current language (English if a key is missing).
        public static string T(string key)
        {
            Ensure();
            string[] row;
            if (!map.TryGetValue(key, out row)) return key;
            return row[1 + Index];
        }
    }
}

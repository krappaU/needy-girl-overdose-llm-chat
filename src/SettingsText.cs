using System.Collections.Generic;
using NGO;
using ngov3;

namespace OllamaJine
{
    /// <summary>The window's texts, in the order of the game's <see cref="LanguageType"/>.</summary>
    internal static class SettingsText
    {
        public static string Of(string id, LanguageType language)
        {
            if (id == "OK") return NgoEx.SystemTextFromType(SystemTextType.Dialog_OK, language);
            if (id == "Cancel") return NgoEx.SystemTextFromType(SystemTextType.Dialog_Cancell, language);
            string[] all;
            if (!Texts.TryGetValue(id, out all)) return id;
            return all[(int)language];
        }

        public static string[] All(string id) { return Texts[id]; }

        private static readonly Dictionary<string, string[]> Texts = new Dictionary<string, string[]>
        {
            //                 JP, EN, CN, KO, TW, VN, FR, IT, GE, SP, RU
            { "Title", new[] { "Ollama設定", "Ollama Settings", "Ollama设置", "Ollama 설정", "Ollama設定", "Cài đặt Ollama", "Réglages Ollama", "Opzioni Ollama", "Ollama-Optionen", "Ajustes de Ollama", "Настройки Ollama" } },
            { "Address", new[] { "アドレス", "Address", "地址", "주소", "位址", "Địa chỉ", "Adresse", "Indirizzo", "Adresse", "Dirección", "Адрес" } },
            { "Model", new[] { "モデル", "Model", "模型", "모델", "模型", "Mô hình", "Modèle", "Modello", "Modell", "Modelo", "Модель" } },
            { "Context", new[] { "コンテキスト長", "Context Size", "上下文长度", "컨텍스트 크기", "上下文長度", "Độ dài ngữ cảnh", "Taille du contexte", "Dimensione del contesto", "Kontextgröße", "Tamaño del contexto", "Размер контекста" } },
            { "KeepAlive", new[] { "メモリに残す時間", "Keep in Memory", "在内存中保留", "메모리에 유지", "在記憶體中保留", "Giữ trong bộ nhớ", "Garder en mémoire", "Tieni in memoria", "Im Speicher halten", "Mantener en memoria", "Держать в памяти" } },
            { "Thinking", new[] { "思考", "Thinking", "思考", "생각하기", "思考", "Suy nghĩ", "Réflexion", "Ragionamento", "Nachdenken", "Razonamiento", "Размышления" } },
            { "Stats", new[] { "チャットでパラメータが変わる", "Chatting changes Ame's stats", "聊天会影响糖糖的数值", "채팅이 아메의 상태에 영향을 줌", "聊天會影響糖糖的數值", "Trò chuyện làm thay đổi chỉ số của Ame", "Discuter modifie les stats d'Ame", "Chattare cambia le statistiche di Ame", "Chatten verändert Ames Werte", "Chatear cambia las estadísticas de Ame", "Общение меняет показатели Амэ" } },
            { "Checking", new[] { "確認中…", "Checking...", "检查中…", "확인 중…", "檢查中…", "Đang kiểm tra...", "Vérification...", "Verifica in corso...", "Wird geprüft ...", "Comprobando...", "Проверка..." } },
            { "NotReachable", new[] { "Ollamaに接続できません", "Can't reach Ollama", "无法连接到Ollama", "Ollama에 연결할 수 없음", "無法連線到Ollama", "Không thể kết nối với Ollama", "Ollama est injoignable", "Ollama non è raggiungibile", "Ollama ist nicht erreichbar", "No se puede conectar con Ollama", "Нет связи с Ollama" } },
            { "NoModel", new[] { "モデルを選んでください", "Please choose a model", "请选择模型", "모델을 선택하세요", "請選擇模型", "Hãy chọn mô hình", "Choisissez un modèle", "Scegli un modello", "Bitte wähle ein Modell", "Elige un modelo", "Выберите модель" } },
            { "NoModels", new[] { "接続OK。でもモデルがありません", "Connected, but there are no models yet", "已连接，但还没有模型", "연결됨. 설치된 모델이 없음", "已連線，但還沒有模型", "Đã kết nối, nhưng chưa có mô hình nào", "Connecté, mais il n'y a aucun modèle", "Connesso, ma non c'è nessun modello", "Verbunden, aber es gibt noch keine Modelle", "Conectado, pero aún no hay modelos", "Подключено, но моделей пока нет" } },
            { "NotInstalled", new[] { "このモデルはインストールされていません", "Connected, but this model isn't installed", "已连接，但未安装此模型", "연결됨. 이 모델은 설치되어 있지 않음", "已連線，但未安裝此模型", "Đã kết nối, nhưng chưa cài mô hình này", "Connecté, mais ce modèle n'est pas installé", "Connesso, ma questo modello non è installato", "Verbunden, aber dieses Modell ist nicht installiert", "Conectado, pero este modelo no está instalado", "Подключено, но эта модель не установлена" } },
            { "Ready", new[] { "接続OK。モデルも使えます", "Connected. The model is ready", "已连接，模型可用", "연결됨. 모델 사용 가능", "已連線，模型可用", "Đã kết nối. Mô hình sẵn sàng", "Connecté. Le modèle est prêt", "Connesso. Il modello è pronto", "Verbunden. Das Modell ist bereit", "Conectado. El modelo está listo", "Подключено. Модель готова" } },
            { "NotSaved", new[] { "設定を保存できません", "Can't save the settings", "无法保存设置", "설정을 저장할 수 없음", "無法儲存設定", "Không thể lưu cài đặt", "Impossible d'enregistrer les réglages", "Impossibile salvare le opzioni", "Die Optionen lassen sich nicht speichern", "No se pueden guardar los ajustes", "Не удаётся сохранить настройки" } },
            { "Keep ", new[] { "標準", "Default", "默认", "기본값", "預設", "Mặc định", "Par défaut", "Predefinito", "Standard", "Predeterminado", "По умолчанию" } },
            { "Keep 0", new[] { "残さない", "Not at all", "不保留", "유지 안 함", "不保留", "Không giữ", "Ne pas garder", "Per niente", "Gar nicht", "Nada", "Не держать" } },
            { "Keep -1m", new[] { "ずっと", "Forever", "一直", "항상", "一直", "Luôn luôn", "Toujours", "Sempre", "Immer", "Siempre", "Всегда" } },
            { "Minutes", new[] { "N分", "N min", "N分钟", "N분", "N分鐘", "N phút", "N min", "N min", "N Min.", "N min", "N мин" } },
            { "Hours", new[] { "N時間", "N h", "N小时", "N시간", "N小時", "N giờ", "N h", "N h", "N Std.", "N h", "N ч" } },
            { "Think default", new[] { "標準", "Default", "默认", "기본값", "預設", "Mặc định", "Par défaut", "Predefinito", "Standard", "Predeterminado", "По умолчанию" } },
            { "Think off", new[] { "オフ", "Off", "关", "끔", "關", "Tắt", "Désactivée", "No", "Aus", "No", "Выкл." } },
            { "Think on", new[] { "オン", "On", "开", "켬", "開", "Bật", "Activée", "Sì", "Ein", "Sí", "Вкл." } },
            { "Think low", new[] { "少し", "Low", "低", "낮음", "低", "Thấp", "Faible", "Basso", "Niedrig", "Bajo", "Мало" } },
            { "Think medium", new[] { "普通", "Medium", "中", "보통", "中", "Vừa", "Moyenne", "Medio", "Mittel", "Medio", "Средне" } },
            { "Think high", new[] { "たくさん", "High", "高", "높음", "高", "Cao", "Élevée", "Alto", "Hoch", "Alto", "Много" } },
            { "Think never", new[] { "このモデルは不可", "Not with this model", "此模型不支持", "이 모델은 불가", "此模型不支援", "Mô hình này không có", "Pas avec ce modèle", "Non con questo modello", "Nicht mit diesem Modell", "No con este modelo", "Не для этой модели" } },
        };
    }
}

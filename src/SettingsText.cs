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
            { "Title", new[] { "AIチャット設定", "AI Chat Settings", "AI聊天设置", "AI 채팅 설정", "AI聊天設定", "Cài đặt chat AI", "Réglages du chat IA", "Opzioni chat IA", "KI-Chat-Optionen", "Ajustes del chat IA", "Настройки ИИ-чата" } },
            { "Address", new[] { "アドレス", "Address", "地址", "주소", "位址", "Địa chỉ", "Adresse", "Indirizzo", "Adresse", "Dirección", "Адрес" } },
            { "Model", new[] { "モデル", "Model", "模型", "모델", "模型", "Mô hình", "Modèle", "Modello", "Modell", "Modelo", "Модель" } },
            { "Context", new[] { "コンテキスト長", "Context Size", "上下文长度", "컨텍스트 크기", "上下文長度", "Độ dài ngữ cảnh", "Taille du contexte", "Dimensione del contesto", "Kontextgröße", "Tamaño del contexto", "Размер контекста" } },
            { "KeepAlive", new[] { "メモリに残す時間", "Keep in Memory", "在内存中保留", "메모리에 유지", "在記憶體中保留", "Giữ trong bộ nhớ", "Garder en mémoire", "Tieni in memoria", "Im Speicher halten", "Mantener en memoria", "Держать в памяти" } },
            { "Thinking", new[] { "思考", "Thinking", "思考", "생각하기", "思考", "Suy nghĩ", "Réflexion", "Ragionamento", "Nachdenken", "Razonamiento", "Размышления" } },
            { "Stream", new[] { "配信コメントもAIが書く", "The AI writes stream comments too", "直播评论也由AI撰写", "방송 댓글도 AI가 작성", "直播留言也由AI撰寫", "AI cũng viết bình luận livestream", "L'IA écrit aussi le chat du live", "L'IA scrive anche la chat della live", "Die KI schreibt auch im Stream-Chat", "La IA también escribe en el directo", "ИИ пишет и комментарии к стримам" } },
            { "Comment", new[] { "コメントする", "Write a comment", "发条评论", "댓글 쓰기", "留言", "Viết bình luận", "Écrire un commentaire", "Scrivi un commento", "Kommentar schreiben", "Escribe un comentario", "Написать комментарий" } },
            { "Stats", new[] { "チャットでパラメータが変わる", "Chatting changes Ame's stats", "聊天会影响糖糖的数值", "채팅이 아메의 상태에 영향을 줌", "聊天會影響糖糖的數值", "Trò chuyện làm thay đổi chỉ số của Ame", "Discuter modifie les stats d'Ame", "Chattare cambia le statistiche di Ame", "Chatten verändert Ames Werte", "Chatear cambia las estadísticas de Ame", "Общение меняет показатели Амэ" } },
            { "Checking", new[] { "確認中…", "Checking...", "检查中…", "확인 중…", "檢查中…", "Đang kiểm tra...", "Vérification...", "Verifica in corso...", "Wird geprüft ...", "Comprobando...", "Проверка..." } },
            { "NotReachable", new[] { "サーバーに接続できません", "Can't reach the server", "无法连接到服务器", "서버에 연결할 수 없음", "無法連線到伺服器", "Không thể kết nối với máy chủ", "Le serveur est injoignable", "Il server non è raggiungibile", "Der Server ist nicht erreichbar", "No se puede conectar con el servidor", "Нет связи с сервером" } },
            { "NoModel", new[] { "モデルを選んでください", "Please choose a model", "请选择模型", "모델을 선택하세요", "請選擇模型", "Hãy chọn mô hình", "Choisissez un modèle", "Scegli un modello", "Bitte wähle ein Modell", "Elige un modelo", "Выберите модель" } },
            { "NoModels", new[] { "接続OK。でもモデルがありません", "Connected, but there are no models yet", "已连接，但还没有模型", "연결됨. 설치된 모델이 없음", "已連線，但還沒有模型", "Đã kết nối, nhưng chưa có mô hình nào", "Connecté, mais il n'y a aucun modèle", "Connesso, ma non c'è nessun modello", "Verbunden, aber es gibt noch keine Modelle", "Conectado, pero aún no hay modelos", "Подключено, но моделей пока нет" } },
            { "NoFiles", new[] { "Hugging Faceのリンクを貼り付けてください", "Paste a link to a model on Hugging Face", "请粘贴Hugging Face的模型链接", "Hugging Face 모델 링크를 붙여넣으세요", "請貼上Hugging Face的模型連結", "Hãy dán liên kết mô hình trên Hugging Face", "Collez le lien d'un modèle Hugging Face", "Incolla il link di un modello Hugging Face", "Füge den Link zu einem Hugging-Face-Modell ein", "Pega el enlace de un modelo de Hugging Face", "Вставьте ссылку на модель с Hugging Face" } },
            { "HubChoose", new[] { "▼からファイルを選んでください", "Choose a file from the list", "请从列表中选择文件", "목록에서 파일을 선택하세요", "請從清單中選擇檔案", "Hãy chọn một tệp trong danh sách", "Choisissez un fichier dans la liste", "Scegli un file dall'elenco", "Wähle eine Datei aus der Liste", "Elige un archivo de la lista", "Выберите файл из списка" } },
            { "HubNothing", new[] { "このリンクに公開モデルはありません", "There is no public model at this link", "此链接没有公开的模型", "이 링크에 공개된 모델이 없음", "此連結沒有公開的模型", "Liên kết này không có mô hình công khai", "Aucun modèle public à ce lien", "Nessun modello pubblico a questo link", "Unter diesem Link gibt es kein öffentliches Modell", "No hay ningún modelo público en este enlace", "По этой ссылке нет открытой модели" } },
            { "HubNoFiles", new[] { "ここに.ggufファイルはありません", "There are no .gguf files at this link", "此链接没有.gguf文件", "이 링크에 .gguf 파일이 없음", "此連結沒有.gguf檔案", "Liên kết này không có tệp .gguf", "Aucun fichier .gguf à ce lien", "Nessun file .gguf a questo link", "Unter diesem Link gibt es keine .gguf-Dateien", "No hay archivos .gguf en este enlace", "По этой ссылке нет файлов .gguf" } },
            { "HubGated", new[] { "このモデルにはログインが必要です", "This model is only for signed-in users", "此模型需要登录才能下载", "로그인해야 받을 수 있는 모델임", "此模型需要登入才能下載", "Mô hình này yêu cầu đăng nhập", "Ce modèle exige de se connecter", "Questo modello richiede l'accesso", "Dieses Modell gibt es nur mit Anmeldung", "Este modelo requiere iniciar sesión", "Эта модель доступна только после входа" } },
            { "HubOffline", new[] { "huggingface.coに接続できません", "Can't reach huggingface.co", "无法连接到huggingface.co", "huggingface.co에 연결할 수 없음", "無法連線到huggingface.co", "Không thể kết nối huggingface.co", "huggingface.co est injoignable", "huggingface.co non è raggiungibile", "huggingface.co ist nicht erreichbar", "No se puede conectar con huggingface.co", "Нет связи с huggingface.co" } },
            { "HubLoading", new[] { "ダウンロード中 {percent}% / {size}", "Downloading: {percent} % of {size}", "正在下载 {percent}% / {size}", "다운로드 중 {percent}% / {size}", "正在下載 {percent}% / {size}", "Đang tải: {percent} % của {size}", "Téléchargement : {percent} % de {size}", "Download: {percent} % di {size}", "Download: {percent} % von {size}", "Descargando: {percent} % de {size}", "Загрузка: {percent} % из {size}" } },
            { "HubResuming", new[] { "続きを準備中 {percent}%", "Checking what is there: {percent} %", "正在检查已下载部分 {percent}%", "받은 부분 확인 중 {percent}%", "正在檢查已下載部分 {percent}%", "Đang kiểm tra phần đã tải: {percent} %", "Vérification du début : {percent} %", "Controllo della parte scaricata: {percent} %", "Vorhandenes wird geprüft: {percent} %", "Comprobando lo descargado: {percent} %", "Проверка загруженного: {percent} %" } },
            { "HubFailed", new[] { "ダウンロードが中断しました", "The download was interrupted", "下载已中断", "다운로드가 중단됨", "下載已中斷", "Quá trình tải bị gián đoạn", "Téléchargement interrompu", "Download interrotto", "Der Download wurde unterbrochen", "La descarga se ha interrumpido", "Загрузка прервана" } },
            { "HubNoSpace", new[] { "空き容量が足りません ({size})", "Not enough free space for {size}", "空间不足，需要{size}", "공간 부족 ({size} 필요)", "空間不足，需要{size}", "Không đủ chỗ trống cho {size}", "Pas assez de place pour {size}", "Spazio insufficiente per {size}", "Zu wenig Speicherplatz für {size}", "No hay espacio para {size}", "Не хватает места для {size}" } },
            { "HubDamaged", new[] { "ファイルが壊れています", "The file is damaged. Try it again", "文件已损坏，请重试", "파일이 손상됨. 다시 시도하세요", "檔案已損壞，請重試", "Tệp bị hỏng. Hãy thử lại", "Fichier endommagé. Réessayez", "File danneggiato. Riprova", "Datei beschädigt. Versuch es erneut", "Archivo dañado. Inténtalo de nuevo", "Файл повреждён. Попробуйте снова" } },
            { "HubExists", new[] { "同じ名前の別ファイルがあります", "Another file has this name already", "已有同名的其他文件", "같은 이름의 다른 파일이 있음", "已有同名的其他檔案", "Đã có tệp khác trùng tên", "Un autre fichier porte déjà ce nom", "C'è già un altro file con questo nome", "Eine andere Datei heißt schon so", "Ya hay otro archivo con este nombre", "Другой файл уже носит это имя" } },
            { "Download", new[] { "ダウンロード", "Download", "下载", "다운로드", "下載", "Tải xuống", "Télécharger", "Scarica", "Laden", "Descargar", "Скачать" } },
            { "Continue", new[] { "再開", "Continue", "继续", "계속", "繼續", "Tiếp tục", "Reprendre", "Continua", "Fortsetzen", "Continuar", "Продолжить" } },
            { "Stop", new[] { "停止", "Stop", "停止", "중지", "停止", "Dừng", "Arrêter", "Interrompi", "Stopp", "Detener", "Стоп" } },
            { "NotInstalled", new[] { "このモデルはインストールされていません", "Connected, but this model isn't installed", "已连接，但未安装此模型", "연결됨. 이 모델은 설치되어 있지 않음", "已連線，但未安裝此模型", "Đã kết nối, nhưng chưa cài mô hình này", "Connecté, mais ce modèle n'est pas installé", "Connesso, ma questo modello non è installato", "Verbunden, aber dieses Modell ist nicht installiert", "Conectado, pero este modelo no está instalado", "Подключено, но эта модель не установлена" } },
            { "Key", new[] { "APIキー", "API Key", "API密钥", "API 키", "API金鑰", "Khóa API", "Clé API", "Chiave API", "API-Schlüssel", "Clave API", "API-ключ" } },
            { "NeedsKey", new[] { "APIキーが違うか、入力されていません", "The API key is missing or wrong", "API密钥缺失或错误", "API 키가 없거나 잘못됨", "API金鑰缺少或錯誤", "Khóa API bị thiếu hoặc sai", "Clé API absente ou incorrecte", "Chiave API mancante o errata", "API-Schlüssel fehlt oder ist falsch", "Falta la clave API o es incorrecta", "API-ключ не указан или неверен" } },
            { "ReadyOnline", new[] { "接続OK。チャットはこのサービスに送信されます", "Connected. Your chat is sent to this service", "已连接。聊天内容会发送到此服务", "연결됨. 채팅 내용이 이 서비스로 전송됨", "已連線。聊天內容會傳送到此服務", "Đã kết nối. Nội dung chat sẽ được gửi đến dịch vụ này", "Connecté. Le chat est envoyé à ce service", "Connesso. La chat viene inviata a questo servizio", "Verbunden. Der Chat wird an diesen Dienst gesendet", "Conectado. El chat se envía a este servicio", "Готово. Чат идёт в этот сервис" } },
            { "Keep other", new[] { "サーバーの設定", "Set on the server", "由服务器决定", "서버 설정에 따름", "由伺服器決定", "Do máy chủ quyết định", "Réglé sur le serveur", "Impostato sul server", "Am Server einstellbar", "Según el servidor", "На сервере" } },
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

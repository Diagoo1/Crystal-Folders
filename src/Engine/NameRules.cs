using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace CrystalFolders.Engine
{
    /// <summary>Which colour and symbol suit the name of a folder, in the languages of the program.</summary>
    public static class NameRules
    {
        public class Rule
        {
            public Rule(string symbol, string color, string words) { Symbol = symbol; Color = color; Words = words.Split(' ').Select(Plain).ToArray(); }
            public string Symbol { get; }
            public string Color { get; }
            public string[] Words { get; }
        }

        // The first one that fits counts: the special ones stand before the general ones
        public static readonly Rule[] Rules =
        {
            new("Backup", "Grey", "backup backups نسخ احتياطي احتياطية respaldo respaldos sauvegarde sauvegardes резерв бэкап бекап"),
            new("Archive", "Brown", "archive archives archived old قديم قديمة ارشيف archivo archivos antiguo antiguos ancien anciens архив архивы старое старые"),
            new("Receipt", "Green", "invoice invoices receipt receipts bills فاتورة فواتير ايصالات factura facturas recibo recibos facture factures reçus счет счета чек чеки"),
            new("Handshake", "Teal", "contract contracts agreement agreements عقد عقود اتفاقيات contrato contratos contrat contrats договор договоры"),
            new("People", "Indigo", "client clients customer customers عميل عملاء زبائن cliente clientes clientèle клиент клиенты"),
            new("Money", "Green", "money finance finances budget bank accounting salary salaries فلوس مالية حسابات بنك ميزانية مرتبات رواتب dinero finanzas presupuesto banco argent banque comptabilité деньги финансы бюджет банк зарплата"),
            new("Chart", "Teal", "report reports statistics analytics تقرير تقارير احصائيات informe informes rapport rapports отчет отчеты статистика"),
            new("Megaphone", "Orange", "marketing ads campaign campaigns تسويق اعلانات حملات publicidad campañas publicité маркетинг реклама"),
            new("Camera", "Teal", "camera dcim كاميرا cámara caméra appareil камера"),
            new("Image", "Teal", "photo photos picture pictures image images wallpaper wallpapers screenshots صورة صور خلفيات لقطات foto fotos imagen imágenes fondos capturas captures фото фотографии картинки изображения обои скриншоты"),
            new("Movies", "Red", "movie movies film films cinema series فيلم افلام مسلسل مسلسلات película películas cine cinéma séries фильм фильмы кино сериалы"),
            new("Video", "Red", "video videos clips فيديو فيديوهات vídeo vídeos vidéo vidéos видео"),
            new("Music", "Pink", "music songs song audio sounds موسيقى اغاني اغنية صوتيات اناشيد música canciones audios musique chansons музыка песни аудио"),
            new("Book", "Orange", "book books ebooks library كتاب كتب مكتبة libro libros livre livres bibliothèque книга книги библиотека"),
            new("Study", "Cyan", "study school university college course courses lessons lectures homework exams دراسة مدرسة جامعة كلية كورس كورسات دروس محاضرات واجب امتحانات estudio estudios escuela universidad curso cursos clases école université cours études devoirs учеба школа университет курс курсы лекции уроки"),
            new("Science", "Purple", "science lab research علوم معمل ابحاث ciencia investigación recherche наука исследования"),
            new("Games", "Purple", "game games gaming steam لعبة العاب juego juegos jeu jeux игра игры"),
            new("Code", "Indigo", "code source src projects repos github scripts dev development programming كود برمجة اكواد código programación développement programmation код программирование разработка проекты"),
            new("Paint", "Pink", "design designs art drawings graphics logo logos photoshop تصميم تصاميم تصميمات رسم رسومات لوجو diseño diseños arte dessin dessins graphisme дизайн рисунки графика"),
            new("Download", "Green", "download downloads تنزيل تنزيلات تحميلات التحميلات descarga descargas téléchargement téléchargements загрузки скачанное"),
            new("Tools", "Grey", "program programs software apps tools setup installers برنامج برامج ادوات تطبيقات programa programas aplicaciones herramientas logiciel logiciels outils applications программа программы инструменты софт"),
            new("Travel", "Cyan", "travel trip trips vacation vacations holiday holidays سفر رحلة رحلات اجازة مصيف viaje viajes vacaciones voyage voyages vacances поездка поездки отпуск путешествия"),
            new("Health", "Red", "health medical doctor hospital صحة طبي دكتور مستشفى تحاليل salud médico santé médical здоровье медицина врач"),
            new("Food", "Orange", "food recipes recipe cooking kitchen اكل وصفات طبخ مطبخ comida recetas cocina cuisine recettes еда рецепты кухня"),
            new("Sport", "Red", "sport sports gym fitness workout رياضة جيم تمارين كورة deporte deportes gimnasio спорт тренировки"),
            new("Car", "Grey", "car cars عربية سيارة سيارات coche coches voiture voitures машина автомобиль"),
            new("Cart", "Orange", "shop shopping store orders متجر مشتريات طلبات tienda compras pedidos boutique achats commandes магазин покупки заказы"),
            new("Mail", "Blue", "mail mails email emails letters بريد ايميلات رسائل correo correos courrier courriels почта письма"),
            new("Gift", "Pink", "gift gifts wedding birthday هدية هدايا فرح زفاف regalo regalos boda cumpleaños cadeau cadeaux mariage anniversaire подарки свадьба"),
            new("Kids", "Amber", "kids children baby اطفال اولاد ولاد بيبي niños hijos bebé enfants bébé дети ребенок"),
            new("Home", "Amber", "home house family بيت منزل عائلة عيلة شقة casa hogar familia maison famille дом семья"),
            new("Heart", "Pink", "favorite favorites favourites love مفضلة مفضلات favorito favoritos favori favoris избранное"),
            new("Lock", "Black", "private secret personal خاص سري شخصي privado secreto privé secrets личное секретно"),
            new("Star", "Amber", "important urgent مهم مهمة عاجل importante urgente важное срочно"),
            new("Work", "Brown", "work job office business company شغل عمل وظيفة مكتب شركة trabajo oficina empresa negocio travail bureau entreprise работа офис компания бизнес"),
            new("Document", "Blue", "document documents docs files papers مستند مستندات ملفات اوراق وثائق documento documentos papeles papiers fichiers документ документы файлы бумаги"),
            new("Cloud", "Blue", "cloud onedrive dropbox سحابة nube nuage облако"),
        };

        public static Rule? Find(string name)
        {
            var words = Words(name);
            return Rules.FirstOrDefault(r => r.Words.Any(w => words.Any(n => Same(n, w))));
        }

        /// <summary>All words of the short name are in the long one.</summary>
        public static bool Has(string name, string part)
        {
            var words = Words(name);
            var parts = Words(part);
            return parts.Count > 0 && parts.All(p => words.Any(w => Same(w, p)));
        }

        /// <summary>"contracts, client files" are two of them.</summary>
        public static List<string> Phrases(string text) => text.Split(',', '،', ';', '؛', '\n').Select(p => p.Trim()).Where(p => p != "").ToList();

        /// <summary>One of the phrases is in the name.</summary>
        public static bool HasAny(string name, string phrases) => Phrases(phrases).Any(p => Has(name, p));

        private static bool Same(string word, string rule) => word == rule || (word.StartsWith("ال", StringComparison.Ordinal) && word.Substring(2) == rule);

        /// <summary>"Work_Photos2024" is work and photos.</summary>
        public static List<string> Words(string name)
        {
            var words = new List<string>();
            var word = new StringBuilder();
            void End() { if (word.Length > 0) { words.Add(Plain(word.ToString())); word.Clear(); } }
            for (var i = 0; i < name.Length; i++)
            {
                var c = name[i];
                if (!char.IsLetter(c) && CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) { End(); continue; }
                if (i > 0 && char.IsUpper(c) && char.IsLower(name[i - 1])) End();
                word.Append(c);
            }
            End();
            return words;
        }

        // Without accents and small differences of writing
        private static string Plain(string word)
        {
            var plain = new StringBuilder();
            foreach (var c in word.ToLowerInvariant().Normalize(NormalizationForm.FormD))
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && c != 'ـ') plain.Append(c == 'ة' ? 'ه' : c == 'ى' ? 'ي' : c);
            return plain.ToString();
        }
    }
}

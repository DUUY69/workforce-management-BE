using Microsoft.EntityFrameworkCore;
using WorkforceManagement.Api.Data;

namespace WorkforceManagement.Api.Services;

/// <summary>
/// Ensures career page CMS text is valid UTF-8 Vietnamese (fixes sqlcmd encoding issues on Windows).
/// </summary>
public static class RecruitmentContentSeed
{
    private const string BrandItemsJson =
        """{"items":[{"name":"PASSION COFFEE","short":"Cà phê hiện đại, trải nghiệm từ trái tim.","description":"<p>PASSION được sinh ra từ tình yêu chân thành dành cho cà phê Việt. Chúng tôi tin rằng hạt cà phê không chỉ là nông sản, mà là trái tim và đam mê của những con người sống hết mình với nghề.</p><p>Tên gọi PASSION — Đam mê — được chọn bởi đó là tinh thần dẫn lời trong mọi việc chúng tôi làm. Niềm đam mê này kết nối từ người trồng, người rang, đến người pha và cuối cùng là người thưởng thức.</p><p>Mỗi tách cà phê PASSION là một câu chuyện được kể bằng hương vị — đậm đà, tinh tế và chân thật.</p>","imageUrl":"/images/brands/passio-store.jpg","logoUrl":"/images/brands/passio-logo.png","linkUrl":"/careers#apply"},{"name":"BETEA TEA & MORE","short":"Trà thanh mát, năng lượng tích cực.","description":"<p>BETEA là thương hiệu trà hiện đại hướng đến trải nghiệm cao cấp với mức giá dễ tiếp cận. Chúng tôi tập trung phát triển những thức uống thanh mát, cân bằng vị trà, dễ ngấm và hương thơm, phù hợp với nhịp sống năng động của khách hàng trẻ.</p><p>Tại cốt lõi, BETEA thể hiện tinh thần tích cực, tươi mới và gần gũi. Mỗi sản phẩm được tạo nên từ sự kết hợp giữa nguyên liệu chọn lọc, công thức được nghiên cứu kỹ lưỡng và phong cách phục vụ hiện đại.</p><p>Không chỉ dừng lại ở trà sữa, BETEA còn xây dựng hệ sản phẩm đa dạng từ trà trái cây, trà sữa, trà nguyên bản đến các dòng thức uống sáng tạo theo mùa.</p>","imageUrl":"/images/brands/betea-store.jpg","logoUrl":"/images/brands/betea-logo.png","linkUrl":"/careers#apply"},{"name":"Deer Coffee","short":"Good coffee daily, mọi lúc, mọi nơi.","description":"<p>Deer Coffee là thương hiệu cà phê theo đuổi tinh thần Daily Coffee — gần gũi, tiện lợi và phù hợp với nhịp sống mỗi ngày. Chúng tôi hướng đến việc mang lại những ly cà phê chất lượng ổn định, dễ thưởng thức và dễ nạp năng lượng để đồng hành cùng khách hàng trong mọi khoảnh khắc.</p><p>Với hình ảnh trẻ trung, vui vẻ và năng động, Deer Coffee tạo nên không gian thân thiện, hiện đại và dễ kết nối. Mỗi sản phẩm được phát triển dựa trên sự cân bằng giữa hương vị, chất lượng nguyên liệu và tính tiện dụng.</p><p>Không chỉ tập trung vào cà phê, Deer Coffee còn xây dựng hệ thức uống đa dạng từ latte, cà phê sáng tạo đến các dòng thức uống theo mùa. Mỗi ly Deer Coffee mang tinh thần tích cực, tươi mới và gần gũi — ngon ổn định, dễ tiếp cận và sẵn sàng đồng hành cùng bạn mỗi ngày.</p>","imageUrl":"/images/brands/deer-store.jpg","logoUrl":"/images/brands/deer-logo.png","linkUrl":"/careers#apply"}]}""";

    private const string FooterJson =
        """{"footer":{"siteName":"UNI GROUP","siteBadge":"UG","siteTagline":"DREAM. INNOVATE. LEAD.","internalLabel":"Nội bộ","address":"74 Trường Sa, Phường 2, Quận Bình Thạnh, TP.HCM","phone":"(+84) 0900 000 000","email":"recruitment@unigroups.vn","mapLinkUrl":"https://maps.app.goo.gl/t7pri75TukG47G6b6","mapEmbedUrl":"https://www.google.com/maps?q=Deer+Coffee+-+Nhà+Văn+Hóa+Sinh+Viên,+Lưu+Hữu+Phước,+Đông+Hòa,+Thủ+Đức,+Hồ+Chí+Minh&hl=vi&z=17&output=embed","copyrightText":"UNI GROUP — Careers. All rights reserved.","internalUrl":"/auth/login","headerNav":[{"label":"VỀ CHÚNG TÔI","href":"/careers#about"},{"label":"THƯƠNG HIỆU","href":"/careers#brands"},{"label":"ỨNG TUYỂN","href":"/careers#apply"},{"label":"VÌ SAO GIA NHẬP","href":"/careers#why-join"},{"label":"TIN TỨC","href":"/careers#blog"},{"label":"LIÊN HỆ","href":"/careers#contact"}],"quickLinks":[{"label":"Về chúng tôi","href":"/careers#about"},{"label":"Thương hiệu","href":"/careers#brands"},{"label":"Ứng tuyển","href":"/careers#apply"},{"label":"Tin tức","href":"/careers#blog"}],"socials":[{"label":"Facebook","href":"https://facebook.com","icon":"fb"},{"label":"Instagram","href":"https://instagram.com","icon":"ig"},{"label":"LinkedIn","href":"https://linkedin.com","icon":"in"}]}}""";

    private static readonly Dictionary<string, (string Title, string? Subtitle, string? Content, string? ImageUrl, string? ExtraJson)> Seeds = new()
    {
        ["hero"] = (
            "Gia nhập Uni Group",
            "CƠ HỘI NGHỀ NGHIỆP TRONG NGÀNH F&B",
            "<p>Khám phá môi trường làm việc chuyên nghiệp, năng động và luôn khuyến khích mỗi cá nhân chủ động học hỏi, phát huy thế mạnh và từng bước xây dựng lộ trình phát triển rõ ràng.</p><p>Với hệ sinh thái F&B đa dạng, UNI Group mang đến nhiều cơ hội trải nghiệm ở các lĩnh vực từ vận hành cửa hàng, dịch vụ khách hàng, sản phẩm, marketing đến quản lý và phát triển hệ thống. Đây là nơi bạn có thể tích lũy kinh nghiệm thực tế, mở rộng năng lực và đồng hành cùng một tập thể không ngừng đổi mới để tạo nên những trải nghiệm tốt hơn cho khách hàng.</p>",
            "/images/brands/deer-store.jpg",
            """{"eyebrow":"CAREERS AT UNI GROUP","ctaPrimary":"ỨNG TUYỂN NGAY","ctaSecondary":"TÌM HIỂU UNI GROUP","gallery":["/images/brands/passio-store.jpg","/images/brands/deer-store.jpg","/images/brands/betea-store.jpg","/images/brands/deer-logo.png"]}"""
        ),
        ["about"] = (
            "Về chúng tôi",
            "UNI GROUP",
            "<p>UNI Group là hệ sinh thái F&B đa dạng, được xây dựng trên nền tảng nhiều năm kinh nghiệm trong vận hành, quản lý và mở rộng chuỗi cửa hàng. Với mạng lưới điểm bán trải dài tại nhiều khu vực, chúng tôi không ngừng hoàn thiện chất lượng sản phẩm, dịch vụ và trải nghiệm khách hàng.</p><p>Bên cạnh hoạt động kinh doanh tại cửa hàng, UNI Group còn đầu tư vào hệ thống vận hành, đào tạo nhân sự, phát triển sản phẩm, công nghệ quản lý và chuỗi cung ứng. Mỗi thương hiệu trong hệ sinh thái đều có định hướng riêng, nhưng cùng chia sẻ một mục tiêu chung: tạo ra những mô hình F&B hiệu quả, bền vững và gần gũi với khách hàng.</p><p>Chúng tôi tin rằng sự phát triển lâu dài được tạo nên từ con người, tư duy đổi mới và khả năng vận hành nhất quán. Vì vậy, UNI Group luôn xây dựng môi trường làm việc chuyên nghiệp, khuyến khích tinh thần chủ động, hợp tác và không ngừng học hỏi để mỗi cá nhân có thể phát huy năng lực và đồng hành cùng sự phát triển của toàn hệ sinh thái.</p>",
            "/images/brands/deer-store.jpg",
            null
        ),
        ["vision"] = (
            "Tầm nhìn & Sứ mệnh",
            null,
            "<p><strong>Tầm nhìn:</strong> Trở thành hệ sinh thái F&B được yêu thích và tin cậy tại Việt Nam.</p><p><strong>Sứ mệnh:</strong> Mang đến trải nghiệm sản phẩm tuyệt vời và môi trường làm việc tích cực cho mọi thành viên.</p>",
            null,
            null
        ),
        ["brands"] = (
            "Thương hiệu của chúng tôi",
            "PASSION · BETEA · Deer Coffee",
            "<p>Ba mô hình cửa hàng — mỗi thương hiệu có phong cách riêng, cùng một tiêu chuẩn phục vụ và cơ hội phát triển nghề nghiệp.</p>",
            "/images/brands/passio-store.jpg",
            BrandItemsJson
        ),
        ["why_join"] = (
            "Vì sao gia nhập",
            "Những giá trị và phúc lợi giúp bạn phát triển bền vững cùng UNI Group.",
            null,
            null,
            """{"valuesLabel":"GIÁ TRỊ CỐT LÕI","benefitsLabel":"PHÚC LỢI","testimonialsLabel":"Employee Testimonial","items":[{"icon":"heart","title":"Tận tâm","text":"Chúng tôi trân trọng từng thành viên trong đội ngũ.","imageUrl":"/images/brands/passio-store.jpg"},{"icon":"star","title":"Xuất sắc","text":"Luôn hướng tới chất lượng cao nhất trong mọi việc làm.","imageUrl":"/images/brands/betea-store.jpg"},{"icon":"shield","title":"Tin cậy","text":"Làm việc với sự trung thực và tinh thần đồng đội.","imageUrl":"/images/brands/deer-store.jpg"},{"icon":"light","title":"Đổi mới","text":"Không ngừng học hỏi và cải tiến mỗi ngày.","imageUrl":"/images/brands/passio-store.jpg"}],"testimonials":[{"quote":"Môi trường cởi mở, được học hỏi và trao quyền mỗi ngày — đây là nơi phù hợp để phát triển bản thân.","name":"Nguyễn Thị Mai","role":"Barista — PASSION COFFEE"},{"quote":"Tinh thần đồng đội mang đến năng lượng tích cực, giúp mình gắn bó lâu dài với công ty.","name":"Trần Văn Hùng","role":"Shift Leader — BETEA"},{"quote":"Tuổi trẻ là trải nghiệm không ngừng — môi trường chuyên nghiệp và lành mạnh giúp mình trưởng thành mỗi ngày.","name":"Lê Thị Hương","role":"Thu ngân — Deer Coffee"}]}"""
        ),
        ["benefits"] = (
            "Phúc lợi",
            null,
            null,
            null,
            """{"items":[{"icon":"discount","title":"Giảm giá sản phẩm","text":"Ưu đãi dành cho nhân viên."},{"icon":"money","title":"Thu nhập cạnh tranh","text":"Lương thưởng theo hiệu suất."},{"icon":"book","title":"Đào tạo","text":"Chương trình phát triển nghề nghiệp."},{"icon":"party","title":"Hoạt động team","text":"Gắn kết đồng nghiệp thường xuyên."}]}"""
        ),
        ["contact"] = (
            "Liên hệ tuyển dụng",
            null,
            "<p>Email: recruitment@unigroups.vn</p><p>Hotline: 0900 000 000</p>",
            null,
            FooterJson
        ),
        ["apply"] = (
            "Đăng ký nhận tin tuyển dụng",
            "Để dễ dàng là bước khởi đầu làm việc cùng bạn.",
            null,
            null,
            """{"eyebrow":"ỨNG TUYỂN NGAY"}"""
        ),
        ["news"] = (
            "Tin tức",
            null,
            null,
            null,
            null
        ),
    };

    public static async Task EnsureAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (!await db.Database.CanConnectAsync()) return;

        var hasTable = await TableExistsAsync(db);
        if (!hasTable) return;

        foreach (var (key, seed) in Seeds)
        {
            var row = await db.CareerPageSections.FirstOrDefaultAsync(s => s.SectionKey == key);
            if (row == null)
            {
                db.CareerPageSections.Add(new CareerPageSection
                {
                    SectionKey = key,
                    Title = seed.Title,
                    Subtitle = seed.Subtitle,
                    Content = seed.Content,
                    ImageUrl = seed.ImageUrl,
                    ExtraJson = seed.ExtraJson,
                    SortOrder = Seeds.Keys.ToList().IndexOf(key) + 1,
                    IsActive = true,
                });
                continue;
            }

            var needTextFix = NeedsFix(row.Title) || NeedsFix(row.Subtitle) || NeedsFix(row.Content) || NeedsFix(row.ExtraJson);
            var needLegacyNav = key == "contact"
                && row.ExtraJson != null
                && (row.ExtraJson.Contains("#jobs", StringComparison.Ordinal)
                    || row.ExtraJson.Contains("VIỆC LÀM", StringComparison.Ordinal)
                    || row.ExtraJson.Contains("VI?C", StringComparison.OrdinalIgnoreCase));
            var needHeroGallery = key == "hero"
                && (string.IsNullOrWhiteSpace(row.ExtraJson)
                    || !row.ExtraJson.Contains("\"gallery\"", StringComparison.Ordinal));
            var needBrandLinks = key == "brands" && row.ExtraJson?.Contains("#jobs", StringComparison.Ordinal) == true;
            var needBrandUpgrade = key is "brands" or "contact"
                && (string.IsNullOrWhiteSpace(row.ExtraJson)
                    || row.ExtraJson.Contains("/@fs/", StringComparison.Ordinal)
                    || row.ExtraJson.Contains("Thuong hieu", StringComparison.OrdinalIgnoreCase)
                    || row.ExtraJson.Contains("Noi bo", StringComparison.OrdinalIgnoreCase)
                    || (key == "contact" && !row.ExtraJson.Contains("headerNav", StringComparison.Ordinal)));
            var needUniRebrand = NeedsUniRebrand(key, row);

            if (row.UpdatedAt.HasValue && !needTextFix && !needLegacyNav && !needBrandLinks && !needBrandUpgrade && !needHeroGallery && !needUniRebrand)
                continue;

            if (needTextFix || needBrandUpgrade || needLegacyNav || needBrandLinks || needHeroGallery || needUniRebrand)
            {
                row.Title = seed.Title;
                row.Subtitle = seed.Subtitle;
                row.Content = seed.Content;
                if (string.IsNullOrEmpty(row.ImageUrl)
                    || row.ImageUrl.StartsWith("https://images.unsplash.com", StringComparison.Ordinal)
                    || row.ImageUrl.Contains("/@fs/", StringComparison.Ordinal)
                    || needUniRebrand)
                    row.ImageUrl = seed.ImageUrl;
                if (seed.ExtraJson != null)
                    row.ExtraJson = seed.ExtraJson;
            }
        }

        await db.SaveChangesAsync();
    }

    private static bool NeedsUniRebrand(string key, CareerPageSection row)
    {
        static bool HasPassionLegacy(string? text) =>
            !string.IsNullOrEmpty(text)
            && (text.Contains("Passion Cafe", StringComparison.OrdinalIgnoreCase)
                || text.Contains("Passio Coffee", StringComparison.OrdinalIgnoreCase)
                || text.Contains("passioncafe", StringComparison.OrdinalIgnoreCase)
                || text.Contains("Careers at Passion", StringComparison.OrdinalIgnoreCase)
                || text.Contains("\"siteBadge\":\"PC\"", StringComparison.Ordinal));

        return HasPassionLegacy(row.Title)
            || HasPassionLegacy(row.Subtitle)
            || HasPassionLegacy(row.Content)
            || HasPassionLegacy(row.ExtraJson)
            || (key == "hero" && row.Title?.Contains("Passion", StringComparison.OrdinalIgnoreCase) == true);
    }

    private static bool NeedsFix(string? text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        return text.Contains('\u00C3') || text.Contains('\u00C4') || text.Contains('\u00C6')
            || text.Contains('\u00E2') && text.Contains("€")
            || text.Contains("nháº") || text.Contains("chĂºng") || text.Contains("PhĂºc")
            || text.Contains('?') && text.Contains("nh") && text.Contains("p Passion");
    }

    private static async Task<bool> TableExistsAsync(AppDbContext db)
    {
        try
        {
            await db.CareerPageSections.AnyAsync();
            return true;
        }
        catch
        {
            return false;
        }
    }
}

-- Fix UTF-8 Vietnamese text + default images (run: sqlcmd -S .\SQLEXPRESS -d WorkforceManagement -E -f 65001 -i this file)
USE WorkforceManagement;
GO

UPDATE CareerPageSections SET
  Title = N'Gia nhập Passion Cafe',
  Subtitle = N'Cơ hội nghề nghiệp trong ngành F&B',
  Content = N'<p>Khám phá môi trường làm việc năng động, chuyên nghiệp và đầy cơ hội phát triển.</p>',
  ImageUrl = N'https://images.unsplash.com/photo-1495474472287-4d71bcdd2085?w=1200&q=80'
WHERE SectionKey = 'hero';
GO

UPDATE CareerPageSections SET
  Title = N'Về chúng tôi',
  Subtitle = N'Passion Cafe Group',
  Content = N'<p>Passion Cafe là chuỗi cà phê với nhiều thương hiệu trên khắp TP.HCM. Chúng tôi tin rằng thành công đến từ từng con người trong đội ngũ.</p>',
  ImageUrl = N'https://images.unsplash.com/photo-1442512595331-e89e73853f31?w=800&q=80'
WHERE SectionKey = 'about';
GO

UPDATE CareerPageSections SET
  Title = N'Tầm nhìn & Sứ mệnh',
  Content = N'<p><strong>Tầm nhìn:</strong> Trở thành thương hiệu F&B được yêu thích nhất tại Việt Nam.</p><p><strong>Sứ mệnh:</strong> Mang đến trải nghiệm cà phê tuyệt vời và môi trường làm việc tích cực.</p>'
WHERE SectionKey = 'vision';
GO

UPDATE CareerPageSections SET
  Title = N'Thương hiệu của chúng tôi',
  Content = N'<p>Betea · Deer · Passio · Passion Coffee</p>',
  ImageUrl = N'https://images.unsplash.com/photo-1554118811-1e0d58224f24?w=800&q=80'
WHERE SectionKey = 'brands';
GO

UPDATE CareerPageSections SET
  Title = N'Vì sao gia nhập',
  ExtraJson = N'{"items":[{"icon":"heart","title":"Tận tâm","text":"Chúng tôi trân trọng từng thành viên trong đội ngũ."},{"icon":"star","title":"Xuất sắc","text":"Luôn hướng tới chất lượng cao nhất trong mọi việc làm."},{"icon":"shield","title":"Tin cậy","text":"Làm việc với sự trung thực và tinh thần đồng đội."},{"icon":"light","title":"Đổi mới","text":"Không ngừng học hỏi và cải tiến."}]}'
WHERE SectionKey = 'why_join';
GO

UPDATE CareerPageSections SET
  Title = N'Phúc lợi',
  ExtraJson = N'{"items":[{"icon":"discount","title":"Giảm giá sản phẩm","text":"Ưu đãi dành cho nhân viên."},{"icon":"money","title":"Thu nhập cạnh tranh","text":"Lương thưởng theo hiệu suất."},{"icon":"book","title":"Đào tạo","text":"Chương trình phát triển nghề nghiệp."},{"icon":"party","title":"Hoạt động team","text":"Gắn kết đồng nghiệp thường xuyên."}]}'
WHERE SectionKey = 'benefits';
GO

UPDATE CareerPageSections SET
  Title = N'Liên hệ tuyển dụng',
  Content = N'<p>Email: recruitment@passioncafe.vn</p><p>Hotline: 0900 000 000</p>'
WHERE SectionKey = 'contact';
GO

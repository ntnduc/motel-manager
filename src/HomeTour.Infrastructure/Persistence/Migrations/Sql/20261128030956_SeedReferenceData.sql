-- Reference data for a fresh HomeTour database. Idempotent: safe to run repeatedly.
-- Generated from src/HomeTour.Infrastructure/Persistence/Seed/Data/*.json (mirrors DataSeeder, minus the demo user).
-- Applied by the SeedReferenceData migration; EF wraps it in the migration transaction.

-- System services catalog (owner_id NULL), keyed on name_slug
INSERT INTO services (id, name, name_slug, calculation_method, icon, default_unit_name, is_default_selected, is_active, price, owner_id, created_at, updated_at)
SELECT gen_random_uuid(), 'Điện', 'dien', 'PER_UNIT_SIMPLE', 'bolt', 'kWh', true, true, 3500, NULL, now(), now()
WHERE NOT EXISTS (SELECT 1 FROM services WHERE owner_id IS NULL AND name_slug = 'dien');
INSERT INTO services (id, name, name_slug, calculation_method, icon, default_unit_name, is_default_selected, is_active, price, owner_id, created_at, updated_at)
SELECT gen_random_uuid(), 'Nước', 'nuoc', 'PER_UNIT_SIMPLE', 'water', 'm³', true, true, 20000, NULL, now(), now()
WHERE NOT EXISTS (SELECT 1 FROM services WHERE owner_id IS NULL AND name_slug = 'nuoc');
INSERT INTO services (id, name, name_slug, calculation_method, icon, default_unit_name, is_default_selected, is_active, price, owner_id, created_at, updated_at)
SELECT gen_random_uuid(), 'Internet', 'internet', 'FIXED_PER_ROOM', 'wifi', 'phòng', false, true, 100000, NULL, now(), now()
WHERE NOT EXISTS (SELECT 1 FROM services WHERE owner_id IS NULL AND name_slug = 'internet');
INSERT INTO services (id, name, name_slug, calculation_method, icon, default_unit_name, is_default_selected, is_active, price, owner_id, created_at, updated_at)
SELECT gen_random_uuid(), 'Rác', 'rac', 'FIXED_PER_PERSON', 'trash', 'người', false, true, 20000, NULL, now(), now()
WHERE NOT EXISTS (SELECT 1 FROM services WHERE owner_id IS NULL AND name_slug = 'rac');
INSERT INTO services (id, name, name_slug, calculation_method, icon, default_unit_name, is_default_selected, is_active, price, owner_id, created_at, updated_at)
SELECT gen_random_uuid(), 'Gửi xe', 'gui-xe', 'FIXED_PER_NUMBER', 'motorbike', 'xe', false, true, 100000, NULL, now(), now()
WHERE NOT EXISTS (SELECT 1 FROM services WHERE owner_id IS NULL AND name_slug = 'gui-xe');

-- Default code configs (property_id NULL), keyed on code
INSERT INTO code_configs (id, code, property_id, prefix, suffix, format, format_date_pattern, length, reset_type, created_at, updated_at)
SELECT gen_random_uuid(), 'CONTRACT', NULL, '', '', 'HD{date}{counter}', 'MMyy', 4, 'MONTHLY', now(), now()
WHERE NOT EXISTS (SELECT 1 FROM code_configs WHERE property_id IS NULL AND code = 'CONTRACT');
INSERT INTO code_configs (id, code, property_id, prefix, suffix, format, format_date_pattern, length, reset_type, created_at, updated_at)
SELECT gen_random_uuid(), 'INVOICE', NULL, '', '', 'HDN{date}{counter}', 'MMyy', 4, 'MONTHLY', now(), now()
WHERE NOT EXISTS (SELECT 1 FROM code_configs WHERE property_id IS NULL AND code = 'INVOICE');

-- Vietnam locations
INSERT INTO provinces (code, name, full_name) VALUES
  ('01', 'Hà Nội', 'Thành phố Hà Nội'),
  ('02', 'Hà Giang', 'Tỉnh Hà Giang'),
  ('04', 'Cao Bằng', 'Tỉnh Cao Bằng'),
  ('06', 'Bắc Kạn', 'Tỉnh Bắc Kạn'),
  ('08', 'Tuyên Quang', 'Tỉnh Tuyên Quang'),
  ('10', 'Lào Cai', 'Tỉnh Lào Cai'),
  ('11', 'Điện Biên', 'Tỉnh Điện Biên'),
  ('12', 'Lai Châu', 'Tỉnh Lai Châu'),
  ('14', 'Sơn La', 'Tỉnh Sơn La'),
  ('15', 'Yên Bái', 'Tỉnh Yên Bái'),
  ('17', 'Hòa Bình', 'Tỉnh Hòa Bình'),
  ('19', 'Thái Nguyên', 'Tỉnh Thái Nguyên'),
  ('20', 'Lạng Sơn', 'Tỉnh Lạng Sơn'),
  ('22', 'Quảng Ninh', 'Tỉnh Quảng Ninh'),
  ('24', 'Bắc Giang', 'Tỉnh Bắc Giang'),
  ('25', 'Phú Thọ', 'Tỉnh Phú Thọ'),
  ('26', 'Vĩnh Phúc', 'Tỉnh Vĩnh Phúc'),
  ('27', 'Bắc Ninh', 'Tỉnh Bắc Ninh'),
  ('30', 'Hải Dương', 'Tỉnh Hải Dương'),
  ('31', 'Hải Phòng', 'Thành phố Hải Phòng'),
  ('33', 'Hưng Yên', 'Tỉnh Hưng Yên'),
  ('34', 'Thái Bình', 'Tỉnh Thái Bình'),
  ('35', 'Hà Nam', 'Tỉnh Hà Nam'),
  ('36', 'Nam Định', 'Tỉnh Nam Định'),
  ('37', 'Ninh Bình', 'Tỉnh Ninh Bình'),
  ('38', 'Thanh Hóa', 'Tỉnh Thanh Hóa'),
  ('40', 'Nghệ An', 'Tỉnh Nghệ An'),
  ('42', 'Hà Tĩnh', 'Tỉnh Hà Tĩnh'),
  ('44', 'Quảng Bình', 'Tỉnh Quảng Bình'),
  ('45', 'Quảng Trị', 'Tỉnh Quảng Trị'),
  ('46', 'Thừa Thiên Huế', 'Tỉnh Thừa Thiên Huế'),
  ('48', 'Đà Nẵng', 'Thành phố Đà Nẵng'),
  ('49', 'Quảng Nam', 'Tỉnh Quảng Nam'),
  ('51', 'Quảng Ngãi', 'Tỉnh Quảng Ngãi'),
  ('52', 'Bình Định', 'Tỉnh Bình Định'),
  ('54', 'Phú Yên', 'Tỉnh Phú Yên'),
  ('56', 'Khánh Hòa', 'Tỉnh Khánh Hòa'),
  ('58', 'Ninh Thuận', 'Tỉnh Ninh Thuận'),
  ('60', 'Bình Thuận', 'Tỉnh Bình Thuận'),
  ('62', 'Kon Tum', 'Tỉnh Kon Tum'),
  ('64', 'Gia Lai', 'Tỉnh Gia Lai'),
  ('66', 'Đắk Lắk', 'Tỉnh Đắk Lắk'),
  ('67', 'Đắk Nông', 'Tỉnh Đắk Nông'),
  ('68', 'Lâm Đồng', 'Tỉnh Lâm Đồng'),
  ('70', 'Bình Phước', 'Tỉnh Bình Phước'),
  ('72', 'Tây Ninh', 'Tỉnh Tây Ninh'),
  ('74', 'Bình Dương', 'Tỉnh Bình Dương'),
  ('75', 'Đồng Nai', 'Tỉnh Đồng Nai'),
  ('77', 'Bà Rịa - Vũng Tàu', 'Tỉnh Bà Rịa - Vũng Tàu'),
  ('79', 'Hồ Chí Minh', 'Thành phố Hồ Chí Minh'),
  ('80', 'Long An', 'Tỉnh Long An'),
  ('82', 'Tiền Giang', 'Tỉnh Tiền Giang'),
  ('83', 'Bến Tre', 'Tỉnh Bến Tre'),
  ('84', 'Trà Vinh', 'Tỉnh Trà Vinh'),
  ('86', 'Vĩnh Long', 'Tỉnh Vĩnh Long'),
  ('87', 'Đồng Tháp', 'Tỉnh Đồng Tháp'),
  ('89', 'An Giang', 'Tỉnh An Giang'),
  ('91', 'Kiên Giang', 'Tỉnh Kiên Giang'),
  ('92', 'Cần Thơ', 'Thành phố Cần Thơ'),
  ('93', 'Hậu Giang', 'Tỉnh Hậu Giang'),
  ('94', 'Sóc Trăng', 'Tỉnh Sóc Trăng'),
  ('95', 'Bạc Liêu', 'Tỉnh Bạc Liêu'),
  ('96', 'Cà Mau', 'Tỉnh Cà Mau')
ON CONFLICT (code) DO NOTHING;
INSERT INTO districts (code, name, full_name, province_code) VALUES
  ('001', 'Ba Đình', 'Quận Ba Đình', '01'),
  ('002', 'Hoàn Kiếm', 'Quận Hoàn Kiếm', '01'),
  ('005', 'Cầu Giấy', 'Quận Cầu Giấy', '01'),
  ('006', 'Đống Đa', 'Quận Đống Đa', '01'),
  ('491', 'Thanh Khê', 'Quận Thanh Khê', '48'),
  ('492', 'Hải Châu', 'Quận Hải Châu', '48'),
  ('493', 'Sơn Trà', 'Quận Sơn Trà', '48'),
  ('494', 'Ngũ Hành Sơn', 'Quận Ngũ Hành Sơn', '48'),
  ('760', 'Quận 1', 'Quận 1', '79'),
  ('761', 'Quận 12', 'Quận 12', '79'),
  ('764', 'Gò Vấp', 'Quận Gò Vấp', '79'),
  ('765', 'Bình Thạnh', 'Quận Bình Thạnh', '79'),
  ('770', 'Quận 3', 'Quận 3', '79')
ON CONFLICT (code) DO NOTHING;
INSERT INTO wards (code, name, full_name, district_code) VALUES
  ('00001', 'Phúc Xá', 'Phường Phúc Xá', '001'),
  ('00004', 'Trúc Bạch', 'Phường Trúc Bạch', '001'),
  ('00006', 'Vĩnh Phúc', 'Phường Vĩnh Phúc', '001'),
  ('00007', 'Cống Vị', 'Phường Cống Vị', '001'),
  ('00008', 'Liễu Giai', 'Phường Liễu Giai', '001'),
  ('00070', 'Phúc Tân', 'Phường Phúc Tân', '002'),
  ('00073', 'Đồng Xuân', 'Phường Đồng Xuân', '002'),
  ('00076', 'Hàng Mã', 'Phường Hàng Mã', '002'),
  ('00079', 'Hàng Buồm', 'Phường Hàng Buồm', '002'),
  ('00082', 'Hàng Đào', 'Phường Hàng Đào', '002'),
  ('20167', 'Tam Thuận', 'Phường Tam Thuận', '491'),
  ('20170', 'Thanh Khê Tây', 'Phường Thanh Khê Tây', '491'),
  ('20173', 'Thanh Khê Đông', 'Phường Thanh Khê Đông', '491'),
  ('20176', 'Xuân Hà', 'Phường Xuân Hà', '491'),
  ('20179', 'Tân Chính', 'Phường Tân Chính', '491'),
  ('20194', 'Thanh Bình', 'Phường Thanh Bình', '492'),
  ('20197', 'Thuận Phước', 'Phường Thuận Phước', '492'),
  ('20200', 'Thạch Thang', 'Phường Thạch Thang', '492'),
  ('20203', 'Hải Châu I', 'Phường Hải Châu I', '492'),
  ('20206', 'Hải Châu II', 'Phường Hải Châu II', '492'),
  ('26734', 'Tân Định', 'Phường Tân Định', '760'),
  ('26737', 'Đa Kao', 'Phường Đa Kao', '760'),
  ('26740', 'Bến Nghé', 'Phường Bến Nghé', '760'),
  ('26743', 'Bến Thành', 'Phường Bến Thành', '760'),
  ('26746', 'Nguyễn Thái Bình', 'Phường Nguyễn Thái Bình', '760')
ON CONFLICT (code) DO NOTHING;


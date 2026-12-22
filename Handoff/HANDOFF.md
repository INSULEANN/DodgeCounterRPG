# Handoff: RUNE / Dodge & Counter (Windows -> Mac, 2026-12-22)

ผู้ใช้เขียนภาษาไทย ให้ตอบภาษาไทย อ่านไฟล์นี้และ `README.md` (หัวข้อ 0) ก่อนเริ่ม

## โปรเจคคืออะไร
เกมมือถือแนวตั้ง (Unity 6000.6.10f1) สำหรับวิทยานิพนธ์: RPG + Gamification กระตุ้นให้คนอายุ 19-24 แถวสวนเบญจกิติออกกำลังกาย
ทดลอง 4 สัปดาห์ 30 คน แบบ One-Group Pretest-Posttest ฉากต่อสู้ (หลบ/ปัด/สวน + เทิร์นเบส) เล่นได้แล้ว

## สถานะงาน
**โน้ตแยกตามระบบ (ตัวเลข สิ่งที่ทำเพิ่ม งานค้าง): `Handoff/notes/00-สารบัญ.md`** แก้ระบบไหนให้อัปเดตโน้ตของระบบนั้นด้วย

**เสร็จแล้วบน Mac (2026-12-22): หน้าสร้างตัวละคร + Camp + Quests + หน้าวิ่ง + Hero + Shop + Profile + Map + Journal + Settings** ดูภาพใน `Handoff/screenshots/` และรายละเอียดใน `README.md` หัวข้อ 0
- โค้ด: `Scripts/UI/` (`MetaUIManager`, `CharacterCreationScreen`, `CampScreen`, `QuestScreen`, `RunScreen`, `HeroScreen`, `ShopScreen`, `ProfileScreen`, `MapScreen`, `JournalScreen`, `SettingsScreen`, `LeaderboardScreen`, `AccountScreen`, `CollectionScreen`, `NavBar`, `PixelUI`, `PixelIcons`)
- Enable Meta เปิดแล้วใน `Combat.unity`; COMBAT ล็อกจนถึงเลเวล 3; จบไฟต์กลับ Camp ได้
- รับรางวัลที่หน้า Quests; การ์ด Progress Tracks ใน Camp แค่พาไปหน้านั้น
- Hero มีแท็บ Build (แต้ม/สกิล), Gear (สวมไอเทม), Records (สถิติวิ่ง) ไม่มี mockup จัดหน้าตาม flow
- อุปกรณ์และ Agility มีผลในไฟต์แล้ว (`GearEffects`): อาวุธ = ดาเมจ, โล่/เกราะ = HP, รองเท้า = Agility; Agility = โบนัสสวนกลับ + ช่วงหลบกว้างขึ้น (ไม่เกิน 20%), Focus = ดาเมจสกิล + พลังงาน
- สมดุล (2026-12-22): จูนด้วยการจำลองไฟต์ `Tests/EditMode/BalanceSimulator.cs` + `BalanceTests.cs` แก้ตัวเลขแล้วให้รันเทสต์นี้ แต่ละด่านมีเลเวลแนะนำและตัวคูณความแรงศัตรู ฝีมือผู้เล่นในแบบจำลองเป็นค่าสมมติ ควรแทนด้วยข้อมูลทดลองจริง
- สู้ซ้ำได้ EXP/เหรียญวันละ 3 รอบ (`dailyRewardedFights`) ชนะด่านใหม่ครั้งแรกได้เต็มเสมอและไม่กินโควตา
- ลองบน iPhone: พักไว้ก่อน มี `Editor/MobileBuild.cs` ทำโปรเจกต์ Xcode (ยังไม่เคยรัน) และต้องติดตั้ง iOS Build Support ของ Unity ก่อน
- หัวหน้า Quests ใช้ภาพ Camp แทนไปก่อน (ภาพห้องโถงใน mockup ยังไม่มีไฟล์)
- TRAIN เปิดหน้าวิ่ง; บนคอมเป็นก้าวจำลอง (ปุ่ม SIM X1/X10) iPhone อ่านก้าวย้อนหลังจากระบบ (ปิดจอ/ปิดแอปได้), Android ต้องเปิดเกมค้าง; **ยังไม่เคยทดสอบบนเครื่องจริงทั้งคู่**
- ประวัติวิ่งเก็บใน `Profile.runs` (เวลา ก้าว ระยะ แคลอรี ไม่เก็บเส้นทาง) ใช้ทำแท็บ Static และ Leaderboard วิ่งไกลสุด/นานสุดได้
- รอบวิ่งที่ค้างอยู่ถูกเซฟ เปิดเกมใหม่แล้ววิ่งต่อได้ ถ้าไม่เปิดเกมเกิน 6 ชม. จะหยุดให้เอง
- บน iPhone ก้าวในชีวิตประจำวันนอกรอบวิ่งก็นับเข้าเควสต์ (ตั้งแต่เปิดเกมครั้งแรก)
- แคลอรีคิดจากอายุ น้ำหนัก ส่วนสูง (`CalorieModel`, หน้า `BodyScreen`) ข้ามได้ แก้ได้ที่ Hero > Records
- Shop: สินค้า 7 ชิ้นและราคาเป็นค่าสมมติ (`DefaultMetaDefinitions`) ไอเทมสวมใส่ซื้อได้ชิ้นละครั้ง
- Profile: ฉายา 6 แบบ แบนเนอร์ 6 แบบ ปลดล็อกจากการเล่น (`CosmeticSystem`)
- Map: 5 ด่าน (`StageSystem`) ปลดล็อกด้วยเลเวล + ก้าวรวม + ด่านก่อนหน้า รางวัลให้ครั้งแรกที่ผ่าน
- Journal (Camp > Journal): เนื้อเรื่อง และบันทึกรายวันพร้อมกราฟ 7 วัน; Settings (ปุ่มเฟือง): เพลง เสียง ความยาก ตัวช่วยบอกทิศ ข้อมูลร่างกาย
- เนื้อเรื่อง 4 ตอนเป็นฉบับร่างที่ Claude แต่ง รอเจ้าของงานแก้หรืออนุมัติใน `DefaultMetaDefinitions`

**เขียนเสร็จ รอต่อเซิร์ฟเวอร์:** Leaderboard + โปรไฟล์คนอื่น + รางวัลอันดับ, Login/Sign Up/Forgot/Reset/Username/ลบบัญชี
เลือก Supabase; ขั้นตอนอยู่ใน `README.md` หัวข้อ 10 (รัน `Server/supabase.sql` แล้วใส่ URL กับ publishable key ใน `Resources/backend.json`) ทดสอบกับเซิร์ฟเวอร์จำลองเท่านั้น ยังไม่เคยลองกับของจริง
UI ให้อ่านผ่าน `GameProgress` ตัวเดียว; คอมเมนต์ใน `Scripts/Meta/Runtime/MetaGameController.cs` บอกว่าหน้าไหนใช้ API อะไร

## ภาพที่มี
camp (พื้นหลัง), road (การ์ด Next Move), knight, ranger, monk, icon_coin, icon_flame
ไอคอนที่ยังไม่มีภาพจริง (ตอนนี้วาดด้วยโค้ดใน `PixelIcons.cs`): รองเท้า, นาฬิกา, อาหาร/แคลอรี, ดาบไขว้, ม้วนเควสต์, มงกุฎ, ร้านค้า, หมวก, เป้, สมุด, avatar, เฟือง, แม่กุญแจ
(ของเดิมวาดด้วย ComfyUI/FLUX บนเครื่อง Windows ซึ่ง Mac ไม่มี)

## User flow "RUNE" (Canva: https://canva.link/lcd02rmabnmnu92)
- หลัก: เปิดแอป > Login (Email/Google/Apple), Sign Up, Forgot/Reset Password > ครั้งแรก: ตั้ง Username > Create Character เลือก Class > Home
- Home ไปได้: Map, Leaderboard, Quest, Shop, Start! (วิ่ง), Character, Profile
- วิ่ง: กดเริ่ม > วิ่ง > STOP > พอหรือยัง (วิ่งต่อ/เสร็จ)
- Map: เลือกด่าน > ล็อก: กลับไปวิ่งทำภารกิจปลดล็อก / ปลดแล้ว: ด่านเนื้อเรื่องหรือด่านต่อสู้ > ผ่าน: รับรางวัล / ไม่ผ่าน: Try again หรือกลับไปวิ่งให้แข็งแกร่งขึ้น
- Quest: รายวัน/สัปดาห์/ซีซัน > รับรางวัล หรือทำต่อ (ไปหน้าวิ่งหรือด่าน)
- Character: แท็บ Character (Skill/Stats), Gear, Static (สถิติวิ่ง)
- Store: หมวดสินค้า > รายละเอียด > มีแล้ว: สวมใส่ / ซื้อ > เงินไม่พอ: ไป Home หรือ Quest
- Leaderboard: วิ่งไกลสุด / วิ่งต่อเนื่องนานสุด; Daily, Weekly, Season, All-time, สถิติตัวเอง; กดรับรางวัล; ดูโปรไฟล์คนอื่น
- Profile: Username, ฉายา, แบนเนอร์, UID, สถิติ, ตัวละคร

### จุดที่ flow ไม่ตรงกับโค้ด/สเปกเดิม (ถามผู้ใช้เมื่อถึงงานนั้น)
- Season: flow = 3 เดือน, โค้ดตั้งไว้ 28 วัน (ตามการทดลอง 4 สัปดาห์) ทั้งเควสต์และ Leaderboard
- Leaderboard: ทำตาม flow แล้ว (ระยะทาง/เวลาที่ขยับจริงต่อเนื่อง มี Weekly) ไม่ใช้จำนวนก้าวตาม mockup
- Login: flow ให้ขึ้นตอนเปิดแอป แต่ตอนนี้ไม่บังคับ เข้าได้จาก Settings หรือ Leaderboard
- ชื่อ Class (knight/ranger/monk), เลเวลปลดล็อก 3, เป้า 3000 ก้าว, รางวัล, เนื้อเรื่อง เป็นค่าสมมติ

## สถานะการทดสอบ (บน Windows)
EditMode 35/35, PlayMode 2/2, LogicTests 60/60 ผ่าน
บน Mac: EditMode 64/64, PlayMode 7/7 ผ่าน (LogicTests ไม่ได้รัน) ยังไม่เคยรันบนมือถือ ยังไม่มีคนฟังเสียง/ลองจังหวะจริง
เทสต์ PlayMode เรียก `PlayerPrefs.DeleteAll()` ทำให้ค่าตั้งของเกมถูกรีเซ็ต
`Tools/LogicTests/run-tests.ps1` เป็นของ Windows บน Mac ใช้ (ปิด Unity ก่อน):

    /Applications/Unity/Unity-6000.6.10f1/Unity.app/Contents/MacOS/Unity -batchmode -projectPath . -runTests -testPlatform EditMode -testResults /tmp/edit.xml -logFile /tmp/edit.log

## ข้อจำกัดของโค้ด
- `Scripts/Core` ต้องเป็น C# 5 ล้วน; `Scripts/Meta/Core` ห้ามใช้ UnityEngine
- เนื้อหาเกมอยู่ใน ScriptableObject ที่ `Assets/Game/Data`; เพิ่มค่าใหม่ใน `DefaultContent.cs` ต้องผ่าน `Editor/DataMigration.cs`
- มี git แล้ว (commit แรก = ของเดิมจาก Windows)
- Android นับก้าว/GPS เฉพาะตอนเปิดแอป; แคลอรีเป็นค่าประมาณ ห้ามใช้วัดผลวิจัย

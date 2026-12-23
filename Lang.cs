using System.Collections.Generic;
using System.Globalization;

namespace DeskFolder
{
    /// 界面语言。写法：T("中文", "English")，按当前语言取一个
    static class L
    {
        public static bool En;
        public static string Code { get => En ? "en" : "zh"; set => En = value == "en"; }
        public static string System => CultureInfo.InstalledUICulture.TwoLetterISOLanguageName == "zh" ? "zh" : "en";
        public static string T(string zh, string en) => En ? en : zh;
        public static string AppName => T("桌面管理软件", "DeskFolder");
        public static string Items(int n) => T(n + " 项", n == 1 ? "1 item" : n + " items");

        // 图案和颜色的名字存档时用中文，这里只管显示
        static readonly Dictionary<string, string> Names = new Dictionary<string, string> {
            {"游戏","Games"},{"工作","Work"},{"社交","Social"},{"其他","Other"},{"音乐","Music"},{"影音","Video"},{"图片","Photos"},{"写作","Writing"},{"小说","Novels"},{"学习","Study"},{"文档","Docs"},{"编程","Code"},{"下载","Downloads"},{"网盘","Cloud"},
            {"浏览器","Browser"},{"邮件","Mail"},{"联系人","Contacts"},{"日程","Calendar"},{"时间","Time"},{"财务","Finance"},{"数据","Data"},{"购物","Shopping"},{"电气","Electrical"},{"图纸","Drawings"},{"工具","Tools"},{"系统","System"},{"服务器","Server"},{"手机","Phone"},
            {"安全","Security"},{"归档","Archive"},{"设计","Design"},{"收藏","Favorites"},{"常用","Starred"},{"生活","Home"},{"旅行","Travel"},{"休闲","Leisure"},{"健康","Health"},{"猫","Cat"},{"宠物","Pets"},{"首字","Letter"},
            {"紫","Purple"},{"蓝","Blue"},{"青","Teal"},{"绿","Green"},{"琥珀","Amber"},{"橙粉","Peach"},{"红","Red"},{"玫红","Rose"},{"棕","Brown"},{"灰","Gray"},{"樱花粉","Sakura"},{"珊瑚","Coral"},{"橙","Orange"},{"柠檬黄","Lemon"},{"草绿","Lime"},
            {"薄荷","Mint"},{"天蓝","Sky"},{"靛蓝","Indigo"},{"薰衣草","Lavender"},{"葡萄紫","Grape"},{"酒红","Burgundy"},{"墨绿","Forest"},{"藏青","Navy"},{"石墨","Graphite"},{"珍珠白","Pearl"},{"极光","Aurora"},{"日落","Sunset"},{"霓虹","Neon"} };
        public static string Name(string zh) => En && Names.TryGetValue(zh, out var e) ? e : zh;
    }
}

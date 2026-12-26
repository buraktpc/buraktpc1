using System.Collections.Generic;
using KelimeZirvesi.Core;
using KelimeZirvesi.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace KelimeZirvesi.Game
{
    public partial class WheelPlayScreen
    {
        string Tr(string tr,string en,string fr) => language == Lang.tr ? tr : language == Lang.fr ? fr : en;

        static readonly Dictionary<string,string> Clues = new Dictionary<string,string> {
            {"bel","Deyim: Birine … bağlamak"}, {"ilk","Sonun karşıtı"}, {"ilik","Kemiğin içindeki yumuşak doku"},
            {"sabır","Deyim: … taşı çatlamak"}, {"burs","Öğrenciye verilen maddi destek"},
            {"sır","Deyim: … gibi saklamak"}, {"arı","Deyim: … gibi çalışmak"}, {"ayna","Yüzünü gösterir"},
            {"ihbar","Bir olayı yetkililere bildirme"}, {"ihmal","Gereken özeni göstermeme"},
            {"hamle","Satrançta bir taşın hareketi"}, {"gösteri","Sahnede izlenir"},
            {"dürüst","Sözünden dönmeyen, doğru kişi"}, {"takip","Birinin izinden gitme"},
            {"bilek","El ile kolun birleştiği yer"}, {"ekim","Kasımdan önceki ay"},
            {"bilmek","Bir konuda bilgi sahibi olmak"}, {"bile","Dahi, hatta"},
            {"kar","Kışın beyaz yağar"}, {"yol","Deyim: … göstermek"}, {"baş","Deyim: … tacı etmek"},
            {"kelime","Sözcük"}, {"kayıt","Bilgiyi saklama işlemi"}, {"niyet","Bir şeyi yapma düşüncesi"},
            {"diken","Gülün batabilen kısmı"}, {"dilek","Mumları üflerken tutulur"},
            {"radar","Hızı veya konumu ölçen cihaz"}, {"engel","Yolu kapatan şey"},
            {"hayalet","Masallarda görülen ürkütücü varlık"}, {"ihanet","Güveni boşa çıkarma"},
            {"toprak","Tohumun filizlendiği yer"}, {"anlam","Bir sözün taşıdığı mana"},
            {"nihayet","Sonunda, en sonunda"}, {"merak","Öğrenme isteği"}, {"liman","Gemiler burada demirler"}
        };

        static void DrawGear(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            var center = ctx.visualElement.contentRect.center + Vector2.down*2;
            p.strokeColor = Color.white;
            p.lineWidth=10;
            p.BeginPath(); p.Arc(center,17,0,360); p.Stroke();
            p.BeginPath();
            for(int i=0;i<8;i++) {
                var d = new Vector2(Mathf.Cos(i*Mathf.PI/4),Mathf.Sin(i*Mathf.PI/4));
                p.MoveTo(center+d*19); p.LineTo(center+d*28);
            }
            p.Stroke();
        }

        void ShowSettings()
        {
            if (game == null || game.Failed || game.Complete || holdHud) return;
            CloseHintTray(); wheel.ClearSelection(); overlay.Clear();
            var card = Card(Strings.Get("settings"),936);
            var body = card[0];
            void Toggle(string key, bool enabled)
            {
                var row = ShopRow(key=="music"?"star_on":"hint_bulb",Strings.Get(key),null);
                row.style.width = Length.Percent(100);
                var b = Ui.Button(Strings.Get(enabled?"on":"off"),enabled?"btn_green":"btn_blue",()=>{
                    eco.Store.Update(d=>{if(key=="music") d.settings.music=!enabled; else d.settings.sfx=!enabled;});
                    if (key=="music") { if(enabled) music.Pause(); else if(music.clip!=null) music.Play(); }
                    else { if(ambience!=null) ambience.mute=enabled; if(enabled) { audioSource.Stop(); StopVictory(); } else Play(correctClip,.45f); }
                    eco.Flush();
                    ShowSettings();
                },266,94);
                b.name=key; row.Add(b);body.Add(row);
            }
            Toggle("music",eco.Store.Data.settings.music);
            Toggle("sfx",eco.Store.Data.settings.sfx);
            var life=Ui.Button(Local("Can ayarları","Lives"),"btn_blue",()=>{CloseOverlay();ShowHeartModes();},680,104);
            life.style.marginTop=22;body.Add(life);
            body.Add(ShopHeading(Strings.Get("language")));
            var note=Ui.Text(Tr("Dil değişince açık bölüm yeniden başlar. Tamamlanan bölümler korunur.",
                "Changing language restarts this puzzle. Completed levels are saved.",
                "Changer de langue relance la partie. Les niveaux terminés sont conservés."),32,Ui.Ink);
            note.style.whiteSpace=WhiteSpace.Normal;note.style.width=760;body.Add(note);
            foreach(var lang in new[]{Lang.tr,Lang.en,Lang.fr})
            {
                var button=Ui.Button(TextUtil.Names[lang],lang==language?"btn_green":"btn_blue",()=>{
                    if(lang==language)return;
                    eco.Store.Update(d=>d.lang=lang);
                    eco.Flush();
                    var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                    UnityEngine.SceneManagement.SceneManager.LoadScene(scene.name);
                },660,100);
                button.style.marginTop=12;body.Add(button);
            }
            if(language==Lang.tr)
            {
                var source=Ui.Text("Soru modu kaynakları: Vikisözlük (CC BY-SA 4.0) ve Vikiveri. Kısaltılıp düzenlendi.",26,Ui.Ink);
                source.style.whiteSpace=WhiteSpace.Normal;source.style.width=760;source.style.marginTop=20;body.Add(source);
            }
            var close=DismissButton("eco.shop.close",CloseOverlay);
            close.style.marginTop=28;body.Add(close);
            OpenOverlay(card);
        }
    }
}

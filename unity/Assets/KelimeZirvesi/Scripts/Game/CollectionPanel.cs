using System.Linq;
using KelimeZirvesi.Core;
using KelimeZirvesi.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace KelimeZirvesi.Game
{
    public partial class WheelPlayScreen
    {
        void ApplyCollection(CosmeticDef preview=null)
        {
            if (!stage || eco == null) return;
            stage.climber?.ChooseHero(preview?.cat == Category.hero ? preview.id : eco.Cosmetics.Worn(Category.hero)?.id);
            stage.tower?.ChooseLandscape(preview?.cat == Category.landscape ? preview.id : eco.Cosmetics.Worn(Category.landscape)?.id);
        }

        string CollectionName(string id) => id switch
        {
            "cos_guide" => Tr("Dağ rehberi","Mountain guide","Guide de montagne"),
            "cos_fox" => Tr("Kızıl tilki","Red fox","Renard roux"),
            "cos_panda" => Tr("Panda","Panda","Panda"),
            "cos_valley" => Tr("Yeşil vadi","Green valley","Vallée verte"),
            "cos_aurora" => Tr("Kuzey ışıkları","Northern lights","Aurore boréale"),
            "cos_cappadocia" => Tr("Kapadokya","Cappadocia","Cappadoce"),
            _ => id
        };

        void ShowCollection(Category cat,int index)
        {
            var shop=eco.Cosmetics;
            var items=shop.In(cat).ToArray();
            if(items.Length==0) return;
            if(index==int.MinValue) index=System.Array.IndexOf(items,shop.Worn(cat));
            index=(index+items.Length)%items.Length;
            var item=items[index];
            overlay.Clear();
            var controls=ui.Controls;
            var opacity=controls.style.opacity;
            controls.style.opacity=0;
            var shade=overlay.style.backgroundColor;
            overlay.style.backgroundColor=Color.clear;
            var sheet=new VisualElement().Enamel(AlpineUi.Finish.Midnight,150);
            sheet.style.position=Position.Absolute;
            sheet.style.bottom=48;
            sheet.style.width=956;
            sheet.style.height=554;
            sheet.style.alignItems=Align.Center;
            sheet.style.justifyContent=Justify.Center;
            sheet.RegisterCallback<DetachFromPanelEvent>(ev=>{
                if(ev.target!=sheet) return;
                controls.style.opacity=opacity;
                overlay.style.backgroundColor=shade;
                if(this) ApplyCollection();
            });
            VisualElement Row()
            {
                var row=new VisualElement();
                row.style.flexDirection=FlexDirection.Row;
                row.style.alignItems=Align.Center;
                row.style.justifyContent=Justify.SpaceBetween;
                row.style.width=844;
                row.style.height=135;
                sheet.Add(row);
                return row;
            }
            var tabs=Row();
            tabs.Add(Ui.Button(Tr("Karakter","Hero","Héros"),cat==Category.hero?"btn_green":"btn_blue",()=>ShowCollection(Category.hero,int.MinValue),412,106));
            tabs.Add(Ui.Button(Tr("Manzara","Scenery","Décor"),cat==Category.landscape?"btn_green":"btn_blue",()=>ShowCollection(Category.landscape,int.MinValue),412,106));
            var pager=Row();
            pager.Add(Ui.Button("<","btn_blue",()=>ShowCollection(cat,index-1),130,116));
            var title=Ui.Text(CollectionName(item.id),46,Color.white,1);
            title.style.width=554;
            pager.Add(title);
            pager.Add(Ui.Button(">","btn_blue",()=>ShowCollection(cat,index+1),130,116));
            var owned=shop.Owns(item.id);
            var worn=shop.Worn(cat)?.id==item.id;
            var currency=item.coins>0?Currency.coins:Currency.diamonds;
            var price=item.Price(currency);
            bool can=owned || (currency==Currency.coins?eco.Wallet.Coins:eco.Wallet.Diamonds)>=price;
            var note=can ? Tr("Önizleme","Preview","Aperçu") : Tr("Yetersiz bakiye","Insufficient funds","Solde insuffisant");
            sheet.Add(Ui.Text($"{note}   ·   {index+1} / {items.Length}",34,new Color(1,.88f,.55f),1));
            var actions=Row();
            var back=DismissButton("back",ShowShop);
            back.style.width=254;
            actions.Add(back);
            var caption=worn?Tr("Seçili","Selected","Sélectionné"):owned?Tr("Kullan","Use","Choisir"):
                Tr("Al","Buy","Acheter")+" · "+price+" "+Strings.Get("eco.item."+currency);
            var button=Ui.Button(caption,can?"btn_green":"btn_blue",()=>{
                if(owned ? shop.Equip(item.id) : shop.Buy(item.id,currency))
                {
                    eco.Flush();
                    ShowCollection(cat,index);
                }
            },570,110);
            button.SetEnabled(can && !worn);
            actions.Add(button);
            OpenOverlay(sheet);
            ApplyCollection(item);
        }
    }
}

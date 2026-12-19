using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Automation;

namespace MathSnap
{
    internal sealed partial class Desktop
    {
        FrameworkElement ModelPicker()
        {
            var menu=new ContextMenu();
            for(int i=0;i<profiles.Items.Count;i++)
            {
                int n=i;
                var choice=new MenuItem{Header=profiles.Items[i].Name+(i==profiles.Selected?"   ✓":""),IsEnabled=pending==null};
                choice.Click+=delegate{SelectProfile(n);};menu.Items.Add(choice);
            }
            menu.Items.Add(new Separator());
            var manage=new MenuItem{Header="管理模型…"};
            manage.Click+=delegate{Go(6);};menu.Items.Add(manage);
            var open=Btn("",delegate{},null,"link","选择当前识别模型");
            open.Click+=delegate{menu.PlacementTarget=open;menu.Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom;menu.IsOpen=true;};
            var text=Text(profiles.Current.Name,14,null,true);
            text.TextTrimming=TextTrimming.CharacterEllipsis;text.MaxWidth=150;
            open.Content=Row(Icon(Glyphs[6],16),Space(7),text,Space(6),Icon("\uE70D",11));
            return Row(Text("识别模型",13,Grey),Space(5),open);
        }
        void ProgressRow()
        {
            var bar=new ProgressBar{Height=3,IsIndeterminate=true,Foreground=Paint(Blue),Background=Paint(Light)};
            var head=Pair(Text("正在识别  ·  "+profiles.Current.Name,14,Blue,true),Btn("取消识别",CancelRecognition,null,"link"));
            var group=Group(head,bar);group.Margin=new Thickness(0,0,0,10);body.Children.Add(group);
        }
        Button RowCommand(Shot row)
        {
            var b=row.Latex.Length>0 && row.Error.Length==0
                ? Btn("复制公式",delegate{CopySelected(row);}, "\uE8C8","link","复制 "+Outputs[settings.Format]+" 公式")
                : Btn(row.Error.Length>0?"查看":"识别",delegate{if(row.Error.Length>0)Preview(row);else Recognize(row,true);},Glyphs[5],"link");
            b.IsEnabled=busyRow!=row;
            return b;
        }
        void Models()
        {
            if(!string.IsNullOrEmpty(profiles.Warning))Info(profiles.Warning,true);
            Info("截图只发给你选中的模型。API Key 由当前 Windows 账户加密保存在本目录。请确认接口地址可信。");
            var stack=Group();
            for(int i=0;i<profiles.Items.Count;i++)
            {
                int n=i;
                var m=profiles.Items[i];
                if(i>0)stack.Children.Add(Rule());
                bool ready=true;
                try{Profiles.Validate(m);}catch{ready=false;}
                var name=Text(m.Name,16,Ink,true);
                name.TextTrimming=TextTrimming.CharacterEllipsis;
                var title=Pair(name,n==profiles.Selected?Pill("当前模型"):PanelBox(null,0,"#FFFFFF","#FFFFFF"));
                var meta=Text(m.Model+"   ·   "+m.BaseUrl,13,Grey);
                meta.TextTrimming=TextTrimming.CharacterEllipsis;meta.Margin=new Thickness(0,7,2,0);meta.ToolTip=m.BaseUrl;
                var left=Group(title,meta);left.Margin=new Thickness(0,0,16,0);
                var commands=Row();
                if(i!=profiles.Selected && ready)commands.Children.Add(Btn("设为默认",delegate{SelectProfile(n);},null,"link"));
                commands.Children.Add(Btn(ready?"编辑 / 测试":"配置 API",delegate{EditProfile(n);}, "\uE70F",ready?"":"primary"));
                if(profiles.Items.Count>1)commands.Children.Add(Btn("",delegate{RemoveProfile(n);}, "\uE74D","flat","移除配置"));
                var line=Pair(left,commands);line.Margin=new Thickness(20,20,16,20);stack.Children.Add(line);
            }
            body.Children.Add(PanelBox(stack));
            var cap=Text("快速添加",17,Ink,true);cap.Margin=new Thickness(0,24,0,12);body.Children.Add(cap);
            var create=Row(Btn("DeepSeek 官方",delegate{EditProfile(-1,true);}, "\uE710"),Space(12),
                Btn("自定义兼容接口",delegate{EditProfile(-1);}, "\uE710"));
            create.Margin=new Thickness(0,0,0,24);
            body.Children.Add(create);
            var local=Pair(Text("不调用 API，用内置公式验证 MathType 粘贴",14,Ink),Btn("复制测试公式",delegate{CopyFormula(new Shot(TestImage(),"测试公式"){Latex=@"\frac{-b\pm\sqrt{b^2-4ac}}{2a}"});}, "\uE8C8","link"));
            var test=PanelBox(local,11,"#F6F9FF");test.Padding=new Thickness(17,10,12,10);
            body.Children.Add(test);
        }
        bool Commit(List<ModelProfile> items,int selected,out string error)
        {
            error="";
            var old=profiles.Items;
            int id=profiles.Selected;
            try
            {
                profiles.Items=items;profiles.Selected=selected;
                profiles.Save();
                return true;
            }
            catch(Exception ex)
            {
                profiles.Items=old;profiles.Selected=id;
                error=ex is ArgumentException||ex is InvalidOperationException?ex.Message:"保存失败。请确认程序文件夹可写，且当前 Windows 账户支持数据保护。";
                return false;
            }
        }
        void SelectProfile(int id)
        {
            if(pending!=null){Notice("请等待当前识别结束。");return;}
            try{Profiles.Validate(profiles.Items[id]);}catch{EditProfile(id);return;}
            string error;
            if(!Commit(profiles.Items,id,out error)){Notice(error,true);return;}
            Draw();Notice("当前模型  ·  "+profiles.Current.Name);
        }
        void RemoveProfile(int id)
        {
            if(pending!=null||profiles.Items.Count<=1)return;
            configOpen=true;
            try{
                if(MessageBox.Show(Window,"删除「"+profiles.Items[id].Name+"」和已保存的密钥？","移除模型",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
                var list=profiles.Items.ToList();list.RemoveAt(id);
                int sel=profiles.Selected;
                if(sel>id)sel--;
                else if(sel==id)sel=0;
                string error;
                if(!Commit(list,sel,out error)){Notice(error,true);return;}
                Draw();
            }finally{configOpen=false;}
        }
        void EditProfile(int id,bool deep=false)
        {
            if(pending!=null||configOpen){Notice("请先结束当前识别。");return;}
            StopRecord();configOpen=true;
            try
            {
                var editor=MakeEditor(id,deep);
                if(editor.ShowDialog()==true){
                    Draw();Notice("配置已加密保存。当前模型  ·  "+profiles.Current.Name);
                }
            }
            finally{configOpen=false;}
        }
        static TextBox Input(string value,int limit=256)
        {
            return new TextBox {Text=value,MaxLength=limit,BorderThickness=new Thickness(0),Padding=new Thickness(1),
                FontSize=14,Foreground=Paint(Ink),Background=Brushes.Transparent,VerticalContentAlignment=VerticalAlignment.Center};
        }
        static StackPanel Field(string title,Control c)
        {
            AutomationProperties.SetName(c,title);
            var label=Text(title,13,Ink,true);label.Margin=new Thickness(0,0,0,6);
            var box=PanelBox(c,7);box.Padding=new Thickness(10,7,10,7);
            var group=Group(label,box);group.Margin=new Thickness(0,0,0,14);
            c.IsKeyboardFocusWithinChanged+=delegate{box.BorderBrush=Paint(c.IsKeyboardFocusWithin?Blue:Line);};
            return group;
        }
        Window MakeEditor(int id,bool deep)
        {
            var source=id>=0?profiles.Items[id].Clone():new ModelProfile();
            if(id<0&&!deep){source.Name="自定义视觉模型";source.Model="";source.BaseUrl="";}
            var area=SystemParameters.WorkArea;
            var dialog=new Window {Title=id<0?"添加模型":"编辑模型",Owner=Window,
                WindowStartupLocation=WindowStartupLocation.CenterOwner,
                Width=Math.Min(690,area.Width-20),Height=Math.Min(733,area.Height-24),
                MinWidth=530,MinHeight=450,Background=Brushes.White,FontFamily=Window.FontFamily,
                FontSize=14,ShowInTaskbar=false,Icon=Window.Icon,UseLayoutRounding=true};
            dialog.Resources[typeof(Button)]=Window.FindResource(typeof(Button));
            var main=new DockPanel();
            dialog.Content=new Border{Child=main,Padding=new Thickness(23,18,23,17),Background=Brushes.White};
            var name=Input(source.Name,36);
            var url=Input(source.BaseUrl,2048);
            var model=Input(source.Model,256);
            var key=new PasswordBox {Password=source.Key??"",MaxLength=4096,BorderThickness=new Thickness(0),Padding=new Thickness(1),FontSize=14};
            var prompt=Input(source.Prompt,6000);
            prompt.TextWrapping=TextWrapping.Wrap;
            prompt.AcceptsReturn=true;prompt.Height=92;prompt.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
            var use=new CheckBox{Content="设为当前识别模型",Foreground=Paint(Ink),IsChecked=id<0||profiles.Selected==id,IsEnabled=id!=profiles.Selected,VerticalAlignment=VerticalAlignment.Center};
            var response=Text("测试仅发送内置公式图，按服务商规则计费。请勿填入不可信的接口地址。",13,Grey);
            response.TextWrapping=TextWrapping.Wrap;response.Margin=new Thickness(0,10,0,11);
            Action<string,bool> status=(s,err)=>{response.Text=s;response.Foreground=Paint(err?"#A44517":Blue);};
            url.TextChanged+=delegate{
                if(key.Password.Length>0){key.Clear();status("地址已更改，请重新填写该地址对应的 API Key。",true);}
            };
            var top=Pair(Text(dialog.Title,21,Ink,true),Pill("OpenAI 兼容  ·  Chat Completions"));
            top.Margin=new Thickness(0,0,0,15);
            DockPanel.SetDock(top,Dock.Top);main.Children.Add(top);
            var fields=Group(Field("配置名称",name),Field("API 地址    例如 https://api.deepseek.com 或 https://host/v1",url),
                    Field("API Key    远程服务必填，本机回环接口可留空",key),
                    Field("视觉模型 ID    DeepSeek 官方使用 deepseek-flash",model),
                    Field("公式识别提示词",prompt),
                    Pair(use,Btn("恢复默认提示词",delegate{prompt.Text=new ModelProfile().Prompt;},null,"link")));
            Func<ModelProfile> read=()=>new ModelProfile{Name=name.Text.Trim(),BaseUrl=url.Text.Trim(),
                Key=key.Password.Trim(),Model=model.Text.Trim(),Prompt=prompt.Text.Trim()};
            var cancel=Btn("取消",delegate{dialog.Close();});
            cancel.IsCancel=true;
            var save=Btn("保存配置",delegate{
                var p=read();
                try{Profiles.Validate(p);}catch(Exception ex){status(SafeError(ex,p),true);return;}
                var list=profiles.Items.ToList();int pos=id<0?list.Count:id;
                if(id<0)list.Add(p);else list[id]=p;
                string error;
                if(!Commit(list,use.IsChecked==true?pos:profiles.Selected,out error)){status(error,true);return;}
                dialog.DialogResult=true;
            },null,"primary");
            var test=Btn("测试图片识别",delegate{},"\uE9F9");
            test.HorizontalAlignment=HorizontalAlignment.Left;
            var foot=Group(response,Pair(test,Row(cancel,Space(10),save)));
            DockPanel.SetDock(foot,Dock.Bottom);main.Children.Add(foot);
            var scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=fields};
            main.Children.Add(scroll);
            CancellationTokenSource check=null;
            dialog.Closed+=delegate{if(check!=null)check.Cancel();key.Clear();};
            test.Click+=async delegate{
                if(check!=null){check.Cancel();return;}
                var p=read();
                try{Profiles.Validate(p);}catch(Exception ex){status(SafeError(ex,p),true);return;}
                save.IsEnabled=fields.IsEnabled=false;
                var cts=new CancellationTokenSource();check=cts;
                object prev=test.Content;test.Content="停止测试";
                status("正在发送内置测试图  x² + y² = 25   ·   "+Vision.Endpoint(p.BaseUrl).Host,false);
                try{
                    var result=await Send(p,TestImage(),cts.Token);
                    cts.Token.ThrowIfCancellationRequested();
                    var tex=Prepare(result);
                    var norm=tex.Replace("{","").Replace("}","").Replace(" ","").Replace("²","^2");
                    bool ok=norm=="x^2+y^2=25";
                    if(tex.Length>120)tex=tex.Substring(0,120)+"…";
                    status((ok?"识别正确，可保存配置。":"接口已响应，请对照 x² + y² = 25 检查结果。")+"返回  "+tex,!ok);
                }
                catch(OperationCanceledException){status("已停止测试。",false);}
                catch(Exception ex){status(SafeError(ex,p),true);}
                finally{check=null;cts.Dispose();test.Content=prev;save.IsEnabled=fields.IsEnabled=true;}
            };
            return dialog;
        }
    }
}

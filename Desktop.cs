using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using Microsoft.Win32;
using System.Threading.Tasks;

class Desktop {
    Window w;
    TextBox src;
    StackPanel results;
    T Get<T>(string n) where T:class {return (T)w.FindName(n);}
    TextBlock Label(string n){return Get<TextBlock>(n);}
    Button Btn(string n){return Get<Button>(n);}
    static Brush Ink(string color){return (Brush)new BrushConverter().ConvertFromString(color);}
    public class Report {
        public object[][] output,tokens,tree,symbols,ir;
        public object[] error,last;
        public object[][] optimized;
        public bool done,verified,lint;
        public int steps;
        public string fix;
    }
    Report data;
    int tab, revision;
    bool dirty, checking, dark, stepping;
    int cursor;
    System.Windows.Threading.DispatcherTimer timer=new System.Windows.Threading.DispatcherTimer();
    string copied="", path="";
    [STAThread] static int Main(string[] args){
        bool test=args.Length>0 && args[0]=="--check";
        try {
            Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
            var d=new Desktop();
            d.Start(test);
            return 0;
        }catch(Exception ex){
            if(test) File.WriteAllText("check.log",ex.ToString());
            else MessageBox.Show(ex.Message,"Midad Studio");
            return 1;
        }
    }
    void Start(bool test){
        checking=test;
        w=(Window)XamlReader.Parse(File.ReadAllText("Desktop.xaml"));
        w.Width=Math.Min(w.Width,SystemParameters.WorkArea.Width);
        w.Height=Math.Min(w.Height,SystemParameters.WorkArea.Height);
        w.Icon=BitmapFrame.Create(new Uri(Path.GetFullPath("Midad.ico")));
        Get<Image>("mark").Source=new IconBitmapDecoder(new Uri(Path.GetFullPath("Midad.ico")),BitmapCreateOptions.None,BitmapCacheOption.OnLoad).Frames[4];
        src=Get<TextBox>("src"); results=Get<StackPanel>("results");
        src.TextChanged+=delegate{
            dirty=true; revision++; data=null; stepping=false;cursor=0; Render(); if(!checking||liveTest){timer.Stop();if(!String.IsNullOrWhiteSpace(src.Text))timer.Start();}
            int lines=src.Text.Split('\n').Length;
            var sb=new StringBuilder();
            for(int i=1;i<=lines;i++){if(i>1)sb.AppendLine(); sb.Append(i);}
            Label("nums").Text=sb.ToString();
            Position();
        };
        src.SelectionChanged+=delegate{Position();};
        src.AddHandler(ScrollViewer.ScrollChangedEvent,new ScrollChangedEventHandler((s,e)=>Get<ScrollViewer>("gutter").ScrollToVerticalOffset(e.VerticalOffset)));
        for(int i=0;i<8;i++){int index=i;Get<RadioButton>("t"+i).Checked+=delegate{tab=index;Render();};}
        timer.Interval=TimeSpan.FromMilliseconds(480);
        timer.Tick+=delegate{timer.Stop();Execute(-2);};
        Btn("step").Click+=delegate{Step();};
        Btn("reset").Click+=delegate{Execute(0);};
        Btn("theme").Click+=delegate{Theme();};
        Btn("fix").Click+=delegate{Fix();};
        Btn("export").Click+=delegate{Export();};
        Btn("fresh").Click+=delegate{if(Discard())Load("","");};
        Btn("layout").Click+=delegate{split=!split;zoom=1;LayoutTree();w.UpdateLayout();Fit();};
        Btn("zin").Click+=delegate{zoom=Math.Min(3,zoom*1.25);Fit();};
        Btn("zout").Click+=delegate{zoom=Math.Max(.3,zoom/1.25);Fit();};
        Btn("fit").Click+=delegate{zoom=1;Fit();};
        Get<ScrollViewer>("scroll").SizeChanged+=delegate{Fit();};
        Btn("saveTree").Click+=delegate{
            var save=new SaveFileDialog{FileName="Midad-Tree.png",Filter="PNG|*.png"};
            try{if(save.ShowDialog(w)==true)SaveDiagram(save.FileName);}catch(Exception ex){MessageBox.Show(ex.Message);}
        };
        Btn("run").Click+=delegate{Run();};
        Btn("copy").Click+=delegate{try{if(copied.Length>0)Clipboard.SetText(copied);}catch{MessageBox.Show("تعذر النسخ، حاول مرة أخرى.");}};
        Btn("error").Click+=delegate{Jump();};
        Btn("guide").Click+=delegate{MessageBox.Show(w,"اكتب أمرًا في كل سطر. كل العمليات متاحة مباشرة.\n\nعرف س     •     تعريف متغير\nس = 10     •     إسناد قيمة صحيحة\nاجمع س ص     •     جمع\nاطرح س ص     •     طرح\nاضرب س 5     •     ضرب\nاقسم س 2     •     قسمة صحيحة\nاطبع س     •     عرض القيمة\n\nاستخدم متغيرًا أو عددًا كمعامل ثانٍ. النتيجة في الأول.\nيمكنك أيضًا كتابة جمع، طرح، ضرب، قسمة.\nكرر 4 أو إذا س >= 6 ثم الأوامر ثم نهاية لكل كتلة.\nانتهى     •     نهاية البرنامج\n\nالتصحيح يقترح تغيير السطر عند وجود بديل واضح.\nF10 خطوة واحدة     Ctrl + Enter تشغيل\nCtrl + S حفظ     Ctrl + O فتح","دليل الأوامر",MessageBoxButton.OK,MessageBoxImage.None,MessageBoxResult.OK,MessageBoxOptions.RtlReading|MessageBoxOptions.RightAlign);};
        Btn("open").Click+=delegate{Open();};Btn("save").Click+=delegate{Save();};
        w.PreviewKeyDown+=(s,e)=>{
            if(e.Key==Key.F10){e.Handled=true;Step();return;}
            if(Keyboard.Modifiers!=ModifierKeys.Control)return;
            if(e.Key==Key.Enter)Run();else if(e.Key==Key.S)Save();else if(e.Key==Key.O)Open();else return;
            e.Handled=true;
        };
        w.Closing+=(s,e)=>{if(!test&&!Discard())e.Cancel=true;};
        if(test){Check();return;}
        w.Loaded+=delegate{Load(File.ReadAllText("example.txt").TrimEnd(),"");};
        new Application().Run(w);
    }
    void Position(){Label("pos").Text="سطر "+(src.GetLineIndexFromCharacterIndex(src.CaretIndex)+1)+" من "+src.Text.Split('\n').Length;}
    bool Discard(){return !dirty||MessageBox.Show(w,"عند المتابعة ستفقد التعديلات غير المحفوظة. هل تريد المتابعة؟","مِداد",MessageBoxButton.YesNo)==MessageBoxResult.Yes;}
    void Load(string text,string file){
        if(text.Length>24000)throw new Exception("الحد الأقصى 24000 حرف.");
        path=file;Label("file").Text=file==""?"main.ar":Path.GetFileName(file);
        src.Text=text;src.IsUndoEnabled=false;src.IsUndoEnabled=true;src.CaretIndex=0;src.ScrollToHome();src.Focus();dirty=false;
        if(!checking){if(text.Length>0)Run();else{timer.Stop();Get<RadioButton>("t0").IsChecked=true;Render();}}
    }
    void Open(){
        var d=new OpenFileDialog{Filter="Arabic code|*.ar;*.txt|All files|*.*"};
        try{if(d.ShowDialog(w)==true&&Discard())Load(File.ReadAllText(d.FileName,new UTF8Encoding(false,true)),d.FileName);}
        catch(Exception e){MessageBox.Show(e.Message);}
    }
    void Save(){
        var d=new SaveFileDialog{FileName=Label("file").Text,Filter="Arabic code|*.ar|Text|*.txt"};
        if(path!="")d.InitialDirectory=Path.GetDirectoryName(path);
        try{if(d.ShowDialog(w)==true)Write(d.FileName);}catch(Exception e){MessageBox.Show(e.Message);}
    }
    void Write(string file){File.WriteAllText(file,src.Text,new UTF8Encoding(false));path=file;Label("file").Text=Path.GetFileName(path);dirty=false;}
    Report Compile(string text,int limit=-1){
        foreach(string exe in new[]{Path.GetFullPath(@"runtime\python.exe")}){
            var info=new ProcessStartInfo(exe,"-B -X utf8 bridge.py "+limit){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};
            try{
                using(var p=Process.Start(info)){
                    p.BeginErrorReadLine();
                    byte[] bytes=Encoding.UTF8.GetBytes(text);
                    p.StandardInput.BaseStream.Write(bytes,0,bytes.Length);p.StandardInput.Close();
                    string json=p.StandardOutput.ReadToEnd();p.WaitForExit();
                    if(p.ExitCode!=0||json.Length==0)continue;
                    
                    return new JavaScriptSerializer{MaxJsonLength=16000000}.Deserialize<Report>(json);
                }
            }catch(System.ComponentModel.Win32Exception){}catch(IOException){}
        }
        throw new Exception("تعذر تشغيل المترجم. فك الضغط بالكامل وتأكد من وجود مجلد runtime.");
    }
    void Run(){Execute(-1);}
    int pending=-1;
    void Step(){
        if(pending>=0)return;
        Execute(stepping && data!=null && !data.done ? cursor+1:1);
    }
    async void Execute(int limit){
        timer.Stop();
        int id=++revision;string text=src.Text;
        bool debug=limit>=0;pending=debug?id:-1;
        if(limit!=-2)Get<RadioButton>(debug?"t7":"t0").IsChecked=true;
        Label("status").Text=limit==-2?"فحص النص":"جارٍ التنفيذ";
        try{
            var result=await Task.Run(()=>Compile(text,limit));
            if(id!=revision)return;
            data=result;stepping=debug;cursor=result.steps;
            Render();
            if(debug && data.error==null && cursor>0)Highlight((int)data.last[0]);
            if(debug && data.error!=null)Jump();
            if(debug && limit==0)src.Select(0,0);
        }catch(Exception ex){if(id==revision){data=null;Render();MessageBox.Show(ex.Message);}}
        finally{if(pending==id)pending=-1;}
    }
    void Highlight(int line){
        var matches=System.Text.RegularExpressions.Regex.Matches(src.Text,@"(?m)^[^\r\n]*");
        if(line<1||line>matches.Count)return;
        var match=matches[line-1];
        src.Select(match.Index,match.Length);
        src.ScrollToLine(line-1);
    }
    void Fix(){
        if(data==null||String.IsNullOrEmpty(data.fix))return;
        if(tab==5)Get<RadioButton>("t0").IsChecked=true; string fix=data.fix;Highlight((int)data.error[0]);
        int end=src.SelectionStart+fix.Length;
        src.SelectedText=fix;src.Select(Math.Min(src.Text.Length,end),0);src.Focus();
        if(!checking)Run();
    }
    void Theme(){
        dark=!dark;
        string[] keys={"Base","Paper","TextInk","Muted","Accent","Line"};
        string[] colors=dark?new[]{"#131526","#25273C","#F4F2FF","#C2C4DB","#B6A4FF","#3A3C58"}:new[]{"#F4F4FB","#FFFFFF","#211E3B","#646078","#6543E8","#E5E4EF"};
        for(int j=0;j<keys.Length;j++)w.Resources[keys[j]]=Ink(colors[j]);
        Btn("theme").Content=dark?"الوضع الفاتح":"الوضع الداكن";Render();
    }
    string ExportText(){
        var b=new StringBuilder();
        var code=tab==6?data.optimized:data.ir;
        foreach(var row in code)b.AppendLine((string)row[1]);
        return b.ToString();
    }
    void Export(){
        if(data==null||data.error!=null||data.lint||!data.done){MessageBox.Show("شغّل البرنامج بنجاح قبل التصدير.");return;}
        var d=new SaveFileDialog{FileName=tab==6?"optimized.ir":"program.ir",Filter="Intermediate code|*.ir|Text|*.txt"};
        try{if(d.ShowDialog(w)==true)File.WriteAllText(d.FileName,ExportText(),new UTF8Encoding(false));}catch(Exception ex){MessageBox.Show(ex.Message);}
    }
    void Jump(){if(tab==5)Get<RadioButton>("t0").IsChecked=true;
        if(data==null||data.error==null)return;
        int line=(int)data.error[0]-1;
        if(line>=0&&line<src.LineCount){src.Focus();Highlight(line+1);}
    }
    void Row(string[] cells,bool head,bool output){
        var g=new Grid();
        for(int i=0;i<cells.Length;i++){
            double weight=cells.Length>1&&i==0&&!output&&tab!=3?.5:1;
            g.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(weight,GridUnitType.Star)});
            bool val=output&&i==cells.Length-1;
            var t=new TextBlock{Text=cells[i],TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center,
                FontSize=val?26:head?14:16,FontWeight=val||head?FontWeights.Bold:FontWeights.SemiBold,
                Foreground=Ink(dark?(val?"#C4B6FF":head?"#ACB0CB":"#F7F6FF"):(val?"#6442DB":head?"#77738E":"#2C2845")),Margin=new Thickness(6,0,6,0)};
            if(!head&&(tab==7&&i>=2||tab==6&&i>0||val||tab==4&&i==1||tab==3&&i==3||tab==1&&i==2||tab==2&&i==1))t.FlowDirection=FlowDirection.LeftToRight;
            Grid.SetColumn(t,i);g.Children.Add(t);
        }
        results.Children.Add(new Border{Child=g,Padding=new Thickness(8,output?13:9,8,output?13:9),Margin=new Thickness(0,0,0,output?9:3),CornerRadius=new CornerRadius(10),Background=Ink(dark?(output?"#403666":results.Children.Count%2==1?"#30324A":"#25273C"):(output?"#F4F2FF":head?"#FFFFFF":results.Children.Count%2==1?"#F7F7FC":"#FFFFFF"))});
        copied+=string.Join("\t",cells)+"\r\n";
    }
    void Render(){
        chart=null;LayoutTree();results.Children.Clear();copied="";Get<ScrollViewer>("scroll").ScrollToTop();
        bool error=data!=null&&data.error!=null;
        Label("status").Text=data==null?"بانتظار التشغيل":error?(data.lint?"راجع السطر "+data.error[0]:"توقف التنفيذ"):"✓ تم التنفيذ";
        Label("status").Foreground=Ink(data==null?"#76728C":error?"#B32648":"#007A5E");
        Label("count").Text=data==null?"":data.ir.Length+" تعليمات   •   "+data.symbols.Length+" متغيرات";
        Btn("error").Visibility=error?Visibility.Visible:Visibility.Collapsed;
        Btn("fix").Visibility=error&&!String.IsNullOrEmpty(data.fix)?Visibility.Visible:Visibility.Collapsed;
        if(data!=null&&!error)Label("status").Text=data.lint?"تم الفحص":stepping?(data.done?"اكتمل التتبّع":"خطوة "+data.steps):"✓ تم التنفيذ";
        if(data==null){Row(new[]{String.IsNullOrWhiteSpace(src.Text)?"اكتب الكود في المحرر ثم اضغط تشغيل.":"بانتظار الفحص…"},true,false);return;}
        if(error){
            copied="السطر "+data.error[0]+"  •  "+data.error[1]+": "+data.error[2]+"\n"+data.error[3]+"\n";
            Btn("error").Content=new TextBlock{Text=copied.Trim(),TextWrapping=TextWrapping.Wrap};
        }
        if(tab==5){Tree();return;}
        if(tab==6){Compare();return;}
        if(tab==7){DebugPanel();return;}
        if(tab==0){
            if(data.lint&&!error){Row(new[]{"الفحص سليم. اضغط تشغيل أو F10 للتتبّع."},true,false);return;}
            if(error)return;
            Row(new[]{data.output.Length==0?"تم التنفيذ دون أوامر طباعة.":"القيم المطبوعة حسب ترتيب التنفيذ"},true,false);
            var map=new Dictionary<string,string>();foreach(var a in data.symbols)map[(string)a[1]]=(string)a[0];
            foreach(var r in data.output)Row(new[]{map[(string)r[1]],"السطر "+r[0],(string)r[2]},false,true);
        }else{
            string[] headers={"","السطر|الكلمة|Token","السطر|نوع الأمر|المعاملات","المتغير|الرمز|التعريف|القيمة","السطر|Intermediate Code"};
            Row(headers[tab].Split('|'),true,false);
            foreach(var r in new[]{data.output,data.tokens,data.tree,data.symbols,data.ir}[tab])Row(Array.ConvertAll(r,x=>Convert.ToString(x)),false,false);
        }
    }
    void DebugPanel(){
        if(data.error!=null)return;
        if(!stepping){Row(new[]{"اضغط F10 لتنفيذ أول تعليمة ومتابعة الذاكرة."},true,false);return;}
        if(cursor==0){Row(new[]{"الذاكرة فارغة. اضغط خطوة للبدء."},true,false);return;}
        Row(new[]{"السطر "+data.last[0],(string)data.last[1]},false,true);
        Row(new[]{"المتغير","الرمز","قبل","بعد"},true,false);
        foreach(var sym in data.symbols){
            bool change=(string)sym[1]==(string)data.last[2];
            string v=(string)sym[3];
            if((int)sym[2]>(int)data.last[0] && v=="?")continue;
            Row(new[]{(string)sym[0],(string)sym[1],change?(string)data.last[3]:v,v},false,change);
        }
        if(data.output.Length>0){
            Row(new[]{"الطباعة حتى هذه الخطوة"},true,false);
            foreach(var o in data.output)Row(new[]{"سطر "+o[0],(string)o[2]},false,false);
        }
        Row(new[]{data.done?"انتهى التنفيذ. خطوة تبدأ من جديد.":"تابع باستخدام F10 أو اضغط إعادة."},true,false);
    }
    void Compare(){
        if(data.error!=null)return;
        if(!data.done){Row(new[]{"أكمل التشغيل لعرض المقارنة."},true,false);return;}
        int a=data.ir.Length,b=data.optimized.Length;
        Row(new[]{"قبل  "+a,"بعد  "+b,"توفير  "+((a-b)*100.0/a).ToString("0.#")+"%"},false,true);
        Row(new[]{data.verified?"✓ تطابقت الذاكرة النهائية وجميع المخرجات":"تعذّر التحقق. تم الاحتفاظ بالأصل."},true,false);
        Row(new[]{"السطر","الأصل","بعد التحسين"},true,false);
        var map=new Dictionary<int,string>();
        foreach(var r in data.optimized)map[(int)r[0]]=(string)r[1];
        foreach(var r in data.ir){
            int n=(int)r[0];Row(new[]{n.ToString(),(string)r[1],map.ContainsKey(n)?map[n]:"—"},false,false);
        }
        Row(new[]{"تصدير IR من هنا يحفظ النسخة المحسّنة."},true,false);
    }
    sealed class Branch {
        public string Title,Sub;
        public int Kind,Line;
        public double Width,Span,Center;
        public List<Branch> Kids=new List<Branch>();
        public Branch(string title,string sub,int kind,int line){
            Title=title;Sub=sub;Kind=kind;Line=line;
            Width=kind==0?132:kind==1?96:kind==3?78:Math.Max(60,Math.Min(164,title.Length*11+22));
        }
        public Branch Add(string title,string sub,int kind,int line){
            var n=new Branch(title,sub,kind,line);Kids.Add(n);return n;
        }
        public double Measure(int depth,ref int max){
            max=Math.Max(max,depth);
            double sum=0;foreach(var child in Kids)sum+=child.Measure(depth+1,ref max);
            Span=Math.Max(Width+12,sum);return Span;
        }
    }
    Canvas chart;
    bool split;
    double zoom=1;
    void LayoutTree(){
        bool active=tab==5&&data!=null&&data.tree.Length>0;
        bool wide=active&&!split;
        Get<Border>("editor").Visibility=wide?Visibility.Collapsed:Visibility.Visible;
        var output=Get<Border>("outputBox");
        Grid.SetColumn(output,wide?0:2);Grid.SetColumnSpan(output,wide?3:1);
        Get<StackPanel>("tools").Visibility=active?Visibility.Visible:Visibility.Collapsed;
        Btn("layout").Content=split?"عرض كامل":"إظهار الكود";
        var sv=Get<ScrollViewer>("scroll");
        sv.HorizontalScrollBarVisibility=active?ScrollBarVisibility.Auto:ScrollBarVisibility.Disabled;
        sv.FlowDirection=active?FlowDirection.LeftToRight:FlowDirection.RightToLeft;
    }
    void Fit(){
        if(tab!=5||chart==null)return;
        var sv=Get<ScrollViewer>("scroll");
        double available=Math.Max(250,sv.ActualWidth-22);
        double scale=Math.Max(.52,Math.Min(Math.Min(1.12,available/chart.Width),Math.Max(200,sv.ActualHeight-8)/chart.Height))*zoom;
        chart.LayoutTransform=new ScaleTransform(scale,scale);
    }
    void Connect(double x,double y,double to,double down){
        var path=new System.Windows.Shapes.Path{Stroke=Ink(dark?"#9D94DC":"#8174C1"),StrokeThickness=1.85,IsHitTestVisible=false};
        double mid=(y+down)/2;
        var g=new PathGeometry();
        var f=new PathFigure{StartPoint=new Point(x,y)};
        f.Segments.Add(new BezierSegment(new Point(x,mid+10),new Point(to,mid-10),new Point(to,down),true));
        g.Figures.Add(f);path.Data=g;chart.Children.Add(path);
    }
    void DrawBranch(Branch n,double left,int depth){
        double x=left+n.Span/2,y=14+depth*96;
        n.Center=x;
        double width=0;foreach(var child in n.Kids)width+=child.Span;
        double start=x-width/2;
        foreach(var child in n.Kids){
            DrawBranch(child,start,depth+1);Connect(x,y+54,child.Center,y+96);
            start+=child.Span;
        }
        bool root=n.Kind==0,leaf=n.Kind==2,body=n.Kind==3;
        string fill=root?"#6142D9":leaf?(dark?"#143D41":"#E8F8F3"):body?(dark?"#483824":"#FFF4D9"):(dark?"#343052":"#F1EEFF");
        string stroke=root?"#6142D9":leaf?(dark?"#33867A":"#99DDCC"):body?"#DFA949":(dark?"#7566B1":"#C4B7F5");
        string fg=root?"#FFFFFF":leaf?(dark?"#8AF1D8":"#116451"):body?(dark?"#FFD389":"#84560C"):(dark?"#F2ECFF":"#422B96");
        var box=new Border{Width=n.Width,Height=54,CornerRadius=new CornerRadius(11),Background=Ink(fill),BorderBrush=Ink(stroke),BorderThickness=new Thickness(1.2)};
        var panel=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        if(n.Sub.Length>0)panel.Children.Add(new TextBlock{Text=n.Sub,FontSize=11,Foreground=Ink(fg),Opacity=.85,FontWeight=FontWeights.SemiBold,TextAlignment=TextAlignment.Center});
        panel.Children.Add(new TextBlock{Text=n.Title,FontSize=root?19:leaf?17:14,FontWeight=FontWeights.Bold,Foreground=Ink(fg),Margin=new Thickness(4,0,4,0),TextAlignment=TextAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis});
        box.Child=panel;box.ToolTip=n.Title;
        if(n.Line>0){
            box.Cursor=Cursors.Hand;
            box.ToolTip=n.Title+"  •  سطر "+n.Line;
            box.MouseLeftButtonUp+=delegate{Get<RadioButton>("t2").IsChecked=true;w.UpdateLayout();src.Focus();Highlight(n.Line);};
        }
        Canvas.SetLeft(box,x-n.Width/2);Canvas.SetTop(box,y);chart.Children.Add(box);
    }
    void Tree(){
        if(data.tree.Length==0)return;
        var root=new Branch("Program","",0,0);
        var parents=new Stack<Branch>();parents.Push(root);copied+="Program\n";
        foreach(var r in data.tree){
            string op=(string)r[1],args=(string)r[2];int line=(int)r[0];
            if(op=="END"&&parents.Count>1){parents.Pop();continue;}
            var node=parents.Peek().Add(op,"L"+line,1,line);
            copied+=new string(' ',parents.Count*2)+"L"+line+" "+op+"  "+args+"\n";
            int i=0;
            foreach(string token in args.Split(new[]{" • "},StringSplitOptions.RemoveEmptyEntries)){
                string role=op=="IF"?new[]{"Left","Operator","Right"}[i]:op=="REPEAT"?"Count":op=="PRINT"?"Value":i==0?"Target":op=="MOV"?"Number":"Source";
                node.Add(token,role,2,line);i++;
            }
            if(op=="IF"||op=="REPEAT")parents.Push(node.Add("Body","",3,line));
        }
        int levels=0;double width=root.Measure(0,ref levels);
        chart=new Canvas{Width=width+20,Height=82+levels*96,FlowDirection=FlowDirection.LeftToRight,HorizontalAlignment=HorizontalAlignment.Center,Background=Ink(dark?"#25273C":"#FFFFFF")};
        DrawBranch(root,10,0);
        results.Children.Add(chart);Fit();
    }
    void SaveDiagram(string file){
        if(chart==null)return;
        double ratio=Math.Min(2,Math.Min(15000/chart.Width,Math.Min(10000/chart.Height,Math.Sqrt(18000000/(chart.Width*chart.Height)))));
        if(ratio<.4)throw new Exception("الشجرة كبيرة جدًا لصورة واحدة. اختصر البرنامج عند التصدير.");
        var bmp=new RenderTargetBitmap((int)Math.Ceiling(chart.Width*ratio),(int)Math.Ceiling(chart.Height*ratio),96,96,PixelFormats.Pbgra32);
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen()){
            var brush=new VisualBrush(chart){Stretch=Stretch.Fill};
            dc.DrawRectangle(brush,null,new Rect(0,0,chart.Width*ratio,chart.Height*ratio));
        }
        bmp.Render(visual);
        var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
        using(var stream=File.Create(file))enc.Save(stream);
    }
    void Snap(string name){
        w.UpdateLayout();
        var bmp=new RenderTargetBitmap((int)w.ActualWidth,(int)w.ActualHeight,96,96,PixelFormats.Pbgra32);
        bmp.Render(VisualTreeHelper.GetParent((Visual)w.Content) as Visual);
        var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
        using(var stream=File.Create(name+".png"))enc.Save(stream);
    }
    bool liveTest;
    void CheckLiveInput(){
        liveTest=true;
        var frame=new System.Windows.Threading.DispatcherFrame();
        var watchdog=new System.Windows.Threading.DispatcherTimer();
        int ticks=0;
        watchdog.Interval=TimeSpan.FromMilliseconds(60);
        watchdog.Tick+=delegate{if(data!=null || ++ticks>180)frame.Continue=false;};
        watchdog.Start();
        System.Windows.Threading.Dispatcher.PushFrame(frame);
        watchdog.Stop();liveTest=false;
        if(data==null||!data.lint)throw new Exception("Live check timeout");
    }
    void Check(){
        w.ShowInTaskbar=false;w.Opacity=0;w.Show();w.UpdateLayout();
        string sample=File.ReadAllText("example.txt").TrimEnd();
        Load(sample,"");data=Compile(src.Text);
        if(data.error!=null||!data.verified)throw new Exception("Example");
        for(int j=0;j<8;j++){Get<RadioButton>("t"+j).IsChecked=true;Render();w.UpdateLayout();if(copied=="")throw new Exception("Tab");}
        Get<RadioButton>("t5").IsChecked=true;w.UpdateLayout();Fit();Snap("Hierarchy");SaveDiagram("Tree.png");
        if(chart==null||chart.Children.Count<30)throw new Exception("Diagram missing");
        Load(File.ReadAllText("loop.ar"),"");data=Compile(src.Text);Render();Theme();w.UpdateLayout();Fit();Snap("Nested");SaveDiagram("LoopTree.png");
        Theme();Load(sample,"");data=Compile(src.Text);Render();
        Get<RadioButton>("t6").IsChecked=true;
        if(!ExportText().Contains("MOV S, 30"))throw new Exception("Export");
        data=Compile(src.Text,5);cursor=data.steps;stepping=true;
        Get<RadioButton>("t7").IsChecked=true;Highlight(5);Render();
        if(src.SelectedText.Trim()!="اجمع س ص")throw new Exception("Highlight");
        stepping=false;
        Get<RadioButton>("t0").IsChecked=true;
        foreach(string op in new[]{"اضرب","اقسم","اطرح","ضرب","قسمة"}){
            src.Text=sample.Replace("اجمع",op);
            data=Compile(src.Text);Render();
            string correct=op.Contains("ضرب")?"200":op=="اطرح"?"-10":"0";
            if(data.error!=null||(string)data.output[0][2]!=correct)throw new Exception("Swap "+op);
            if(op=="اضرب")Snap("product");
        }
        Load("","");liveTest=true;src.Text="عرف سعر\nعرف كمية\nسعر = 17\nكمية = 3\nاضرر سعر كمية\nاطبع سعر\nانتهى";
        CheckLiveInput();w.UpdateLayout();
        if(data.fix!="اضرب سعر كمية"||Btn("fix").Visibility!=Visibility.Visible)throw new Exception("Command suggestion");
        Snap("fix");
        Fix();data=Compile(src.Text);Render();
        if(data.error!=null||(string)data.output[0][2]!="51")throw new Exception("Apply command");
        liveTest=true;src.Text=src.Text.Replace("اطبع سعر","اطبع سعرر");
        CheckLiveInput();w.UpdateLayout();
        if(data.fix!="اطبع سعر")throw new Exception("Name suggestion");
        Fix();data=Compile(src.Text);Render();
        if(data.error!=null||(string)data.output[0][2]!="51")throw new Exception("Apply name");
        Theme();Snap("dark");
        var f=Path.GetTempFileName();try{Write(f);if(File.ReadAllText(f)!=src.Text)throw new Exception("Save");}finally{File.Delete(f);}
        w.Close();File.WriteAllText("check.log","PASS");
    }
}



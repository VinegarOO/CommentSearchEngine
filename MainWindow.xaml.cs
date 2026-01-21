using System;
using System.Diagnostics;
using System.IO;
using System.Media;
using System.Net.Http;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using System.Xml.Linq;
using System.Collections.Concurrent;

namespace CommentSearchEngine
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private List<Comment> savedComments = new List<Comment>();

        public MainWindow()
        {
            InitializeComponent();
        }

        /// <summary>
        /// Добавляет комментарий на форму
        /// </summary>
        /// <param name="comment"></param>
        private void DrawNewComment(Comment comment)
        {
            CommentsStackPanel.Dispatcher.Invoke(()=>
            {
                Grid grid = new Grid()
                {
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    Margin = new Thickness(10),
                };
                grid.RowDefinitions.Add(new RowDefinition() { Height = new GridLength(20) });
                grid.RowDefinitions.Add(new RowDefinition() { Height = new GridLength(20) });
                grid.RowDefinitions.Add(new RowDefinition() { Height = GridLength.Auto });
                TextBlock user = new TextBlock()
                {
                    Text = comment.User,
                    Height = 20,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    TextWrapping = TextWrapping.Wrap,
                };
                Hyperlink hyperlink = new Hyperlink()
                {
                    NavigateUri = new Uri(comment.Url),
                    Inlines = { new Run(comment.Url) }
                };
                hyperlink.RequestNavigate += (sender, e) =>
                {
                    try
                    {
                        Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri)
                        {
                            UseShellExecute = true
                        });
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"Не удалось открыть ссылку: {ex.Message}", "Ошибка",
                                      MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                    e.Handled = true;
                };
                TextBlock url = new TextBlock()
                {
                    Height = 20,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    TextWrapping = TextWrapping.Wrap,
                };
                url.Inlines.Add(hyperlink);
                TextBlock text = new TextBlock()
                {
                    Text = comment.Text,
                    TextWrapping = TextWrapping.Wrap,
                };
                grid.Children.Add(user);
                grid.Children.Add(url);
                grid.Children.Add(text);
                Grid.SetRow(user, 0);
                Grid.SetRow(url, 1);
                Grid.SetRow(text, 2);
                CommentsStackPanel.Children.Add(grid);
                Separator separator = new Separator()
                {
                    BorderBrush = Brushes.Black,
                    Height = 2,
                    Margin = new Thickness(4)
                };
                CommentsStackPanel.Children.Add(separator);
            });
        }

        /// <summary>
        /// Извлекает из html со страницы пользователя комментарий и формирует структуру данных
        /// </summary>
        /// <param name="m"></param>
        /// <param name="user"></param>
        /// <returns></returns>
        /// <exception cref="ArgumentNullException"></exception>
        private Comment GetCommentFromUserPageHtml(Match m, string user)
        {
            Match text = Regex.Match(m.Groups[1].Value, @"<article>([\s\S]*?)</article>");
            Match url = Regex.Match(m.Groups[1].Value, @"Написал <a href=""([\s\S]*?)"">комментарий</a>");

            if (text.Captures.Count == 0 || url.Captures.Count == 0)
            {
                throw new ArgumentNullException();
            }

            MatchCollection paragraphs = Regex.Matches(text.Groups[1].Value, @"<p>([\s\S]*?)</p>");
            StringBuilder commentText = new StringBuilder();
            for (int j = 0; j < paragraphs.Count; j++)
            {
                commentText = commentText.AppendLine(paragraphs[j].Groups[1].Value);
            }
            return new Comment(user: user, text: commentText.ToString(),
                url: $"https://author.today/{url.Groups[1].Value}");
        }

        /// <summary>
        /// Загружает комментарии со страницы пользователя
        /// </summary>
        /// <param name="link"></param>
        /// <returns></returns>
        private List<Comment> GetUserComments(string link)
        {
            List<Comment> comments = new List<Comment>();

            HttpClient client = new HttpClient();
            Task<HttpResponseMessage> request = client.GetAsync(link);
            request.Wait();
            Task<string> data = request.Result.Content.ReadAsStringAsync();
            data.Wait();
            string html = data.Result;
            client.Dispose();

            MatchCollection matches = Regex.Matches(html,
                @"(<div class=""feed-row comment-wrapper"">[\s\S]*?)</footer>[\s\S]*?</article>");

            Match user = Regex.Match(link, @"/u/([\s\S]*?)/");

            foreach (Match m in matches)
            {
                try
                {
                    comments.Add(GetCommentFromUserPageHtml(m, user.Groups[1].Value));
                }
                catch
                {
                    ProcessLogLabel.Dispatcher.Invoke(() => ProcessLogLabel.Text = "Не удалось извлечь комментарий");
                    Console.Beep();
                    continue;
                }
            }
            return comments;
        }

        /// <summary>
        /// Извлекает из html со страницы работы комментарий и формирует структуру данных
        /// </summary>
        /// <param name="m"></param>
        /// <returns></returns>
        /// <exception cref="ArgumentNullException"></exception>
        private Comment GetCommentFromWorkPageHtml(Match m)
        {
            Match user = Regex.Match(m.Groups[1].Value, @"<span class=\\""comment-user-name\\"">([\s\S]*?)</span>"); 
            Match text = Regex.Match(m.Groups[1].Value, @"(<article[\s\S]*?</article>)"); 
            Match url = Regex.Match(m.Groups[1].Value, @"<a data-clipboard=\\""([\s\S]*?)\\""");  

            if (user.Captures.Count == 0 || text.Captures.Count == 0 || url.Captures.Count == 0)
            {
                throw new ArgumentNullException();
            }

            MatchCollection paragraphs = Regex.Matches(text.Groups[1].Value, @"<p>([\s\S]*?)</p>"); 
            StringBuilder commentText = new StringBuilder();
            for (int j = 0; j < paragraphs.Count; j++)
            {
                commentText = commentText.AppendLine(paragraphs[j].Groups[1].Value);
            }
            return new Comment(text: commentText.ToString(),
                url: $"https://author.today{url.Groups[1].Value}", user: user.Groups[1].Value);
        }

        /// <summary>
        /// Загружает комментарии со страницы работы, так же загружает комментарии из свернутых веток
        /// </summary>
        /// <param name="link"></param>
        /// <returns></returns>
        private List<Comment> GetWorkComments(string link)
        {
            List<Comment> comments = new List<Comment>();

            HttpClient client = new HttpClient();
            Task<HttpResponseMessage> request = client.GetAsync(link);
            request.Wait();
            Task<string> data = request.Result.Content.ReadAsStringAsync();
            data.Wait();
            string html = data.Result;

            MatchCollection matches = Regex.Matches(html,
                @"(<div class=\\""comment-wrapper [\s\S]*?)collapsing-area\\""></div>");

            Match work = Regex.Match(link, @"rootId=(\d*)");

            foreach (Match m in matches)
            {
                if (!Regex.IsMatch(m.Groups[1].Value, @"<span class=\\""replies-count\\"">0</span>"))
                {
                    Match match1 = Regex.Match(m.Groups[1].Value, @"AppUtils.Comment.expand\(this, ([\d]*?), [\d]*?, 'Work'\)"); 
                    if (!match1.Success)
                    {
                        ProcessLogLabel.Dispatcher.Invoke(() => ProcessLogLabel.Text = "Не удалось извлечь комментарий");
                        Console.Beep();
                        continue;
                    }

                    request = client.GetAsync(
                        $"https://author.today/comment/loadThread?parentId=" +
                        $"{match1.Groups[1].Value}&rootId={work.Groups[1].Value}&rootType=1");
                    request.Wait();
                    data = request.Result.Content.ReadAsStringAsync();
                    data.Wait();
                    html = data.Result;

                    MatchCollection matches1 = Regex.Matches(html,
                        @"(<div class=\\""comment-wrapper \\""[\s\S]*?)collapsing-area\\""></div>");

                    foreach (Match m1 in matches1)
                    {
                        try
                        {
                            comments.Add(GetCommentFromWorkPageHtml(m));
                        }
                        catch
                        {
                            ProcessLogLabel.Dispatcher.Invoke(() => ProcessLogLabel.Text = "Не удалось извлечь комментарий");
                            Console.Beep();
                            continue;
                        }
                    }
                }
                else
                {
                    comments.Add(GetCommentFromWorkPageHtml(m));
                }
            }
            client.Dispose();

            return comments;
        }

        /// <summary>
        /// Возвращает коллекцию всех комметариев с указанной ссылки
        /// </summary>
        /// <param name="link"></param>
        /// <returns></returns>
        private List<Comment> GetCommentsFromLink(string link)
        {
            List<Comment> comments = new List<Comment>();
            if (link.StartsWith("https://author.today/u/"))
            {
                comments = GetUserComments(link);
            }
            else if (link.StartsWith("https://author.today/comment/load"))
            {
                comments = GetWorkComments(link);
            }
            else
            {
                ProcessLogLabel.Dispatcher.Invoke(()=>ProcessLogLabel.Text = "Ссылка повреждена");
            }
            return comments;
        }

        /// <summary>
        /// Создает список ссылок на все комментарии на странице пользователя
        /// </summary>
        /// <param name="user"></param>
        /// <returns></returns>
        private List<string> GetUserCommentsLinks(string user)
        {
            List<string> result = new List<string>();

            HttpClient client = new HttpClient();
            Task<HttpResponseMessage> request = client.GetAsync($"https://author.today/u/{user}/comments");
            request.Wait();
            Task<string> data = request.Result.Content.ReadAsStringAsync();
            data.Wait();
            string html = data.Result;
            client.Dispose();

            if (html.Contains("запретил(-a) просматривать свою ленту комментариев") && !html.Contains("<span>комментариев</span>"))
            {
                ProcessLogLabel.Dispatcher.Invoke(
                    () => ProcessLogLabel.Text = $"Автор {user} запретил(-a) просматривать свою ленту комментариев");

                Console.Beep(800, 300);
                return [];
            }

            Match match = Regex.Match(html, @">(\d+)</a></li><li class=""next skipToNext"">");
            if (!match.Success)
            {
                ProcessLogLabel.Dispatcher.Invoke(
                    () => ProcessLogLabel.Text = "Что-то пошло не так");
                Console.Beep(800, 300);
                return [];
            }

            int pageCounter = 0;
            try
            {
                pageCounter = Convert.ToInt32(match.Groups[1].Value);
            }
            catch (Exception ex)
            {
                ProcessLogLabel.Dispatcher.Invoke(
                    () => ProcessLogLabel.Text = $"{ex.Message}");
                Console.Beep(800, 300);
                return [];
            }

            for (int i = 1; i <= pageCounter; i++)
            {
                result.Add($"https://author.today/u/{user}/comments?page={i}&sorting=reverse");
            }

            return result;
        }

        /// <summary>
        /// Создает список ссылок на все комментарии на странице работы
        /// </summary>
        /// <param name="work"></param>
        /// <returns></returns>
        private List<string> GetWorkCommentsLinks(string work)
        {
            List<string> result = new List<string>();

            HttpClient client = new HttpClient();
            Task<HttpResponseMessage> request = client.GetAsync($"https://author.today/comment/load?rootId={work}&rootType=1");
            request.Wait();
            Task<string> data = request.Result.Content.ReadAsStringAsync();
            data.Wait();
            string html = data.Result;
            client.Dispose();

            Match match = Regex.Match(html, @">(\d+)</a></li><li class=\\""next skipToNext\\"">");

            if (!match.Success)
            {

                ProcessLogLabel.Dispatcher.Invoke(() => ProcessLogLabel.Text = $"Что-то пошло не так");
                Console.Beep(800, 300);
                return [];
            }

            int pageCounter = 0;
            try
            {
                pageCounter = Convert.ToInt32(match.Groups[1].Value);
            }
            catch (Exception ex)
            {
                ProcessLogLabel.Dispatcher.Invoke(() => ProcessLogLabel.Text = $"{ex.Message}");
                Console.Beep(800, 300);
                return [];
            }

            for (int i = 1; i <= pageCounter; i++)
            {
                result.Add($"https://author.today/comment/load?rootId={work}&rootType=1&page={i}&sorting=reverse");
            }
            return result;
        }

        /// <summary>
        /// Разбирает строку с переносами на отдельные ссылки
        /// Определяет ссылка ведет на страницу работы или пользователя
        /// Загружает html, выделяет отдельные комментарии и формирует из них структуры данных
        /// </summary>
        /// <param name="text"></param>
        /// <returns></returns>
        private List<Comment> GetComments(string text)
        {
            string site = "https://author.today";
            string[] urls = text.Split(Environment.NewLine);
            List<string> links = new List<string>();
            for (int i = 0; i < urls.Length; i++)
            {
                ProcessProgressLabel.Dispatcher.Invoke(() => ProcessProgressLabel.Text = $"{i}/{urls.Length}");
                ProcessLogLabel.Dispatcher.Invoke(() => ProcessLogLabel.Text = "Загружаю список комментариев");
                if (!urls[i].Contains(site)) 
                    continue;
                while (urls[i].Length > 0)
                {
                    if (!urls[i].StartsWith(site))
                        urls[i] = urls[i].Remove(0);
                    else break;
                }
                if (urls[i].Length == 0)
                    continue;
                urls[i] = urls[i].Remove(0, site.Length + 1);

                if (urls[i].StartsWith("work"))
                {
                    urls[i] = urls[i].Remove(0, 5);
                    StringBuilder work = new StringBuilder();
                    for (int j = 0; j < urls[i].Length; j++)
                    {
                        if (urls[i][j] == '?') break;
                        work = work.Append(urls[i][j]);
                    }
                    List<string> workLinks = GetWorkCommentsLinks(work.ToString());
                    for (int j = 0; j < workLinks.Count; j++)
                    {
                        links.Add(workLinks[j]);
                    }
                }
                else if (urls[i].StartsWith("u"))
                {
                    urls[i] = urls[i].Remove(0, 2);
                    StringBuilder user = new StringBuilder();
                    for (int j = 0; j < urls[i].Length; j++)
                    {
                        if (urls[i][j] == '/') break;
                        user = user.Append(urls[i][j]);
                    }
                    List<string> userLinks = GetUserCommentsLinks(user.ToString());
                    for (int j = 0; j < userLinks.Count; j++)
                    {
                        links.Add(userLinks[j]);
                    }
                }
                else continue;
            }

            List<Comment> result = new List<Comment>();
            for (int i = 0; i < links.Count; i++)
            {
                ProcessLogLabel.Dispatcher.Invoke(()=>ProcessLogLabel.Text = "Загружаю комментарии");
                ProcessProgressLabel.Dispatcher.Invoke(() => ProcessProgressLabel.Text = $"{i}({result.Count})/{links.Count}");

                List<Comment> comments = GetCommentsFromLink(links[i]);
                for (int j = 0; j < comments.Count; j++)
                {
                    result.Add(comments[j]);
                }
            }

            return result;
        }

        /// <summary>
        /// Подает вход на GetComments()
        /// Ищет в выводе комментарии с совпадением поискового запроса
        /// </summary>
        private void Search()
        {
            CommentsStackPanel.Dispatcher.Invoke(() => CommentsStackPanel.Children.Clear());
            string links = String.Empty, search = String.Empty;
            LinksTextBox.Dispatcher.Invoke(() => links = LinksTextBox.Text);
            List<Comment> comments = GetComments(links);

            ProcessLogLabel.Dispatcher.Invoke(() => ProcessLogLabel.Text = "Ищу ошибки");
            ProcessProgressLabel.Dispatcher.Invoke(() => ProcessProgressLabel.Text = $"0/{comments.Count + 1}");
            for (int i = 0; i < comments.Count; i++)
            {
                ProcessProgressLabel.Dispatcher.Invoke(() => ProcessProgressLabel.Text = $"{i + 1}/{comments.Count + 1}");
                for (int j = 0; j < comments.Count; j++)
                {
                    if (comments[i].Url == comments[j].Url)
                    {
                        comments.Remove(comments[j]);
                    }
                }
            }

            savedComments = comments;
            ProcessLogLabel.Dispatcher.Invoke(() => ProcessLogLabel.Text = "Ищу запись в комментариях");
            ProcessProgressLabel.Dispatcher.Invoke(() => ProcessProgressLabel.Text = $"0/{savedComments.Count + 1}");

            LinksTextBox.Dispatcher.Invoke(() => search = SearchRequestTextBox.Text);
            for (int i = 0; i < savedComments.Count; i++)
            {
                ProcessProgressLabel.Dispatcher.Invoke(() => ProcessProgressLabel.Text = $"{i + 1}/{savedComments.Count + 1}");
                if (savedComments[i].Text.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    DrawNewComment(savedComments[i]);
                }
            }
            ProcessLogLabel.Dispatcher.Invoke(() => ProcessLogLabel.Text = "На этом все");
        }

        /// <summary>
        /// Ищет информацию в уже загруженных комментариях
        /// </summary>
        private void SearchInLoad()
        {
            CommentsStackPanel.Dispatcher.Invoke(() => CommentsStackPanel.Children.Clear());
            string search = String.Empty;
            ProcessLogLabel.Dispatcher.Invoke(() => ProcessLogLabel.Text = "Ищу запись в комментариях");
            ProcessProgressLabel.Dispatcher.Invoke(() => ProcessProgressLabel.Text = $"0/{savedComments.Count + 1}");

            LinksTextBox.Dispatcher.Invoke(() => search = SearchRequestTextBox.Text);
            for (int i = 0; i < savedComments.Count; i++)
            {
                ProcessProgressLabel.Dispatcher.Invoke(() => ProcessProgressLabel.Text = $"{i + 1}/{savedComments.Count + 1}");
                if (savedComments[i].Text.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    DrawNewComment(savedComments[i]);
                }
            }
            ProcessLogLabel.Dispatcher.Invoke(() => ProcessLogLabel.Text = "На этом все");
        }

        private void On_SearchPressed(object sender, RoutedEventArgs e)
        {
            new Thread(Search).Start();
        }

        private void On_SearchInLoadPressed(object sender, RoutedEventArgs e)
        {
            new Thread(SearchInLoad).Start();
        }

        private void On_HelpPressed(object sender, RoutedEventArgs e)
        {
            Help help = new Help();
            help.Show();
        }

        private void F1_Pressed(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.F1) return;

            Help help = new Help();
            help.Show();
        }

        private struct Comment
        {
            public string Text;
            public string Url;
            public string User;

            public Comment(string text, string url, string user)
            {
                Text = text.Replace("&nbsp;", String.Empty);
                Url = url.Replace("&amp;", "&"); 
                User = user;
            }
        }
    }
}
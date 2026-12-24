namespace UDPServerManager;

public partial class ConnectionPromptForm : Form
{
    // Closing the window means Deny. DialogResult.Cancel means Block.
    private DialogResult userChoice = DialogResult.No;

    private ConnectionPromptForm(string message)
    {
        InitializeComponent();
        Text = "Pending Connection";
        messageLabel.Text = message;
    }

    public static DialogResult ShowConnectionPrompt(string ipAddress, string port, string name)
    {
        using var form = new ConnectionPromptForm($"Allow connection from {name}?\n{ipAddress}:{port}");
        form.ShowDialog();
        return form.userChoice;
    }

    private void allowButton_Click(object sender, EventArgs e) => Choose(DialogResult.Yes);

    private void denyButton_Click(object sender, EventArgs e) => Choose(DialogResult.No);

    private void blockButton_Click(object sender, EventArgs e) => Choose(DialogResult.Cancel);

    private void Choose(DialogResult choice)
    {
        userChoice = choice;
        Close();
    }
}